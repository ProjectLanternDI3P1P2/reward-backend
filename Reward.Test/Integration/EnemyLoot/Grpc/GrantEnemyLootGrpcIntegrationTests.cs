using FluentAssertions;
using Google.Protobuf;
using Grpc.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reward.Contracts.V1;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Infrastructure.Evidence;
using Reward.Infrastructure.Messaging;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;
using Reward.Test.TestSupport;
using InventoryEntity = Reward.Domain.Entities.Inventory;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Test.Integration.EnemyLoot.Grpc;

public sealed class GrantEnemyLootGrpcIntegrationTests(EnemyLootGrpcFixture fixture)
    : EnemyLootGrpcTestBase(fixture)
{
    private const int DrawCount = 2;

    [Theory]
    [InlineData("D04")]
    [InlineData("RPC")]
    [InlineData("historical")]
    [InlineData("concurrent")]
    public async Task Broker_and_rpc_share_a_single_draw_across_both_delivery_orders(string first)
    {
        var token = TestContext.Current.CancellationToken;
        var combat = CombatFixture.Victory();
        combat.IsSimulated = false;
        combat.Participants.RemoveAt(1);
        var run = Guid.Parse(combat.RunId);
        var enemy = Guid.NewGuid();
        combat.DefeatedMonsters.Add(
            new Progression.Combat.V1.DefeatedMonster { ElementId = enemy.ToString() }
        );
        var actor = combat.Participants[0];
        var hero = new SeededHero(
            Guid.Parse(actor.PlayerId),
            Guid.Parse(actor.HeroId),
            ParticipantStatus.Active
        );
        var request = CreateRequest(
            run,
            enemy,
            ConsumableLootSeed.MonsterLootTableId,
            CombatResult.Won,
            hero
        );
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await DataSeeder.SeedCatalogueAsync(db, token);
        await scope
            .ServiceProvider.GetRequiredService<InventoryBoundary>()
            .OpenAsync(run, hero.HeroId, hero.PlayerId, DateTimeOffset.UtcNow, null, token);

        async Task RecordAsync()
        {
            await using var worker = Fixture.Services.CreateAsyncScope();
            var command = CombatResolutionDecoder.Decode(combat.ToByteArray(), combat.MessageId)!;
            var xp = await worker
                .ServiceProvider.GetRequiredService<ISender>()
                .Send<CombatXpRoll?>(command, token);
            xp.Should().NotBeNull();
        }

        if (first == "concurrent")
            await Task.WhenAll(RecordAsync(), GrantAsync(request));
        else
        {
            if (first != "D04")
                await GrantAsync(request);
            if (first == "historical")
                // Before the registry was introduced only reward and reward_item existed.
                await db.Database.ExecuteSqlAsync(
                    $"DELETE FROM reward_enemy_settlement WHERE run_id={run}",
                    token
                );
            await RecordAsync();
        }

        var grant = (await GetRewardsAsync()).Should().ContainSingle().Subject;
        var replay = (await GrantAsync(request)).HeroLoots.Should().ContainSingle().Subject;
        replay.AlreadyGranted.Should().BeTrue();
        replay.RewardId.Should().Be(grant.Id.ToString());
        var facts = await db
            .Database.SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM inventory_evidence WHERE kind='R02' AND run_id={run}"""
            )
            .SingleAsync(token);
        facts.Should().Be(grant.Items.Count);
        var other = request.Clone();
        other.Participants[0].PlayerId = Guid.NewGuid().ToString();
        await ShouldFailWithAsync(() => GrantAsync(other), StatusCode.FailedPrecondition);
        other = request.Clone();
        other.Participants[0].HeroId = Guid.NewGuid().ToString();
        await ShouldFailWithAsync(() => GrantAsync(other), StatusCode.FailedPrecondition);
        if (first == "D04")
        {
            other = request.Clone();
            other.CombatId = Guid.NewGuid().ToString();
            await ShouldFailWithAsync(() => GrantAsync(other), StatusCode.FailedPrecondition);
        }
        if (first == "historical")
        {
            other = request.Clone();
            other.RunId = Guid.NewGuid().ToString();
            await ShouldFailWithAsync(() => GrantAsync(other), StatusCode.FailedPrecondition);
        }
        (await GetRewardsAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Full_bag_is_final_but_a_refusal_or_a_loss_does_not_consume_the_draw()
    {
        var seeded = await SeedAsync(heroCount: 1, fillInventory: true);
        var request = CreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CombatResult.Lost,
            seeded.Heroes[0]
        );
        (await GrantAsync(request)).HeroLoots.Should().BeEmpty();
        request.CombatResult = CombatResult.Won;
        request.Participants[0].Status = ParticipantStatus.Left;
        (await GrantAsync(request)).HeroLoots.Should().BeEmpty();
        request.Participants[0].Status = ParticipantStatus.Active;
        await ShouldFailWithAsync(() => GrantAsync(request), StatusCode.NotFound);
        request.LootTableId = seeded.LootTableId.ToString();
        var result = await GrantAsync(request);
        result.FullInventoryHeroIds.Should().ContainSingle();
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var heroId = seeded.Heroes[0].HeroId;
        await db
            .Inventories.Where(i => i.HeroId == heroId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(i => i.ItemCapacity, 40),
                TestContext.Current.CancellationToken
            );
        var replay = await GrantAsync(request);
        replay.FullInventoryHeroIds.Should().Equal(result.FullInventoryHeroIds);
        replay.HeroLoots.Should().BeEmpty();
        request.Participants[0].PlayerId = Guid.NewGuid().ToString();
        await ShouldFailWithAsync(() => GrantAsync(request), StatusCode.FailedPrecondition);
        (await GetRewardsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task GrantEnemyLoot_WonCombat_CreditsItemsOfTheEnemyLootTableAndPersistsTheReward()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1);
        Guid runId = Guid.NewGuid();
        Guid enemyId = Guid.NewGuid();

        // Act
        EnemyLootReply reply = await GrantAsync(
            CreateRequest(runId, enemyId, seeded.LootTableId, CombatResult.Won, seeded.Heroes[0])
        );

        // Assert the reply only exposes items drawn from the enemy's table.
        reply.EnemyId.Should().Be(enemyId.ToString());
        HeroEnemyLoot heroLoot = reply.HeroLoots.Should().ContainSingle().Subject;
        heroLoot.HeroId.Should().Be(seeded.Heroes[0].HeroId.ToString());
        heroLoot.AlreadyGranted.Should().BeFalse();
        heroLoot
            .Items.Should()
            .OnlyContain(item => seeded.ItemIds.Contains(Guid.Parse(item.ItemId)));
        heroLoot.Items.Sum(item => item.Quantity).Should().Be(DrawCount);

        // Assert the items are in the hero inventory and the reward is persisted once.
        (await GetInventoryItemIdsAsync(seeded.Heroes[0].HeroId))
            .Should()
            .BeSubsetOf(seeded.ItemIds)
            .And.NotBeEmpty();
        RewardEntity reward = (await GetRewardsAsync()).Should().ContainSingle().Subject;
        reward.HeroId.Should().Be(seeded.Heroes[0].HeroId);
        reward.RunId.Should().Be(runId);
        reward.Distribution.Should().Be(RewardDistribution.SharedPerParticipant);
        reward.CauseId.Should().Be(enemyId);
        reward.RecipientPlayerId.Should().Be(seeded.Heroes[0].PlayerId);
        reward.Status.Should().Be(RewardStatus.Applied);
        reward
            .RewardKey.Should()
            .Be(RewardEntity.CreateKey(RewardSourceType.Monster, enemyId, seeded.Heroes[0].HeroId));
        reward.Items.Should().OnlyContain(item => item.ItemInstanceId != null);
    }

    [Fact]
    public async Task GrantEnemyLoot_LostCombat_GeneratesNoReward()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1);

        // Act
        EnemyLootReply reply = await GrantAsync(
            CreateRequest(
                Guid.NewGuid(),
                Guid.NewGuid(),
                seeded.LootTableId,
                CombatResult.Lost,
                seeded.Heroes[0]
            )
        );

        // Assert
        reply.HeroLoots.Should().BeEmpty();
        (await GetRewardsAsync()).Should().BeEmpty();
        (await GetInventoryItemIdsAsync(seeded.Heroes[0].HeroId)).Should().BeEmpty();
    }

    [Fact]
    public async Task GrantEnemyLoot_SameEnemyReceivedAgain_ReturnsTheSameLootWithoutDuplicatingIt()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1);
        GrantEnemyLootRequest request = CreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            seeded.LootTableId,
            CombatResult.Won,
            seeded.Heroes[0]
        );
        EnemyLootReply first = await GrantAsync(request);
        IReadOnlyList<Guid> inventoryBeforeReplay = await GetInventoryItemIdsAsync(
            seeded.Heroes[0].HeroId
        );

        // Act
        EnemyLootReply replay = await GrantAsync(request);

        // Assert
        HeroEnemyLoot replayedLoot = replay.HeroLoots.Should().ContainSingle().Subject;
        replayedLoot.AlreadyGranted.Should().BeTrue();
        replayedLoot.RewardId.Should().Be(first.HeroLoots[0].RewardId);
        replayedLoot.Items.Should().BeEquivalentTo(first.HeroLoots[0].Items);
        (await GetRewardsAsync()).Should().ContainSingle();
        (await GetInventoryItemIdsAsync(seeded.Heroes[0].HeroId))
            .Should()
            .BeEquivalentTo(inventoryBeforeReplay);
    }

    [Fact]
    public async Task GrantEnemyLoot_ParticipantWhoLeft_ReceivesNothing()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 2);
        GrantEnemyLootRequest request = CreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            seeded.LootTableId,
            CombatResult.Won,
            seeded.Heroes[0],
            seeded.Heroes[1] with
            {
                Status = ParticipantStatus.Left,
            }
        );

        // Act
        EnemyLootReply reply = await GrantAsync(request);

        // Assert
        reply
            .HeroLoots.Should()
            .ContainSingle()
            .Which.HeroId.Should()
            .Be(seeded.Heroes[0].HeroId.ToString());
        (await GetInventoryItemIdsAsync(seeded.Heroes[1].HeroId)).Should().BeEmpty();
    }

    [Fact]
    public async Task GrantEnemyLoot_UnknownLootTable_ReturnsNotFound()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1);

        // Act
        Func<Task> action = () =>
            GrantAsync(
                CreateRequest(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    CombatResult.Won,
                    seeded.Heroes[0]
                )
            );

        // Assert
        await ShouldFailWithAsync(action, StatusCode.NotFound);
    }

    [Fact]
    public async Task GrantEnemyLoot_LootTableOfAnotherSource_ReturnsFailedPrecondition()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1, lootTableSource: "CHEST");

        // Act
        Func<Task> action = () =>
            GrantAsync(
                CreateRequest(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    seeded.LootTableId,
                    CombatResult.Won,
                    seeded.Heroes[0]
                )
            );

        // Assert
        await ShouldFailWithAsync(action, StatusCode.FailedPrecondition);
        (await GetRewardsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task GrantEnemyLoot_InventoryFull_SkipsTheHeroAndPersistsNothing()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1, fillInventory: true);
        int itemCountBefore = (await GetInventoryItemIdsAsync(seeded.Heroes[0].HeroId)).Count;

        // Act
        EnemyLootReply reply = await GrantAsync(
            CreateRequest(
                Guid.NewGuid(),
                Guid.NewGuid(),
                seeded.LootTableId,
                CombatResult.Won,
                seeded.Heroes[0]
            )
        );

        // Assert the call succeeds and reports the hero that received nothing.
        reply.HeroLoots.Should().BeEmpty();
        reply
            .FullInventoryHeroIds.Should()
            .ContainSingle()
            .Which.Should()
            .Be(seeded.Heroes[0].HeroId.ToString());
        (await GetRewardsAsync()).Should().BeEmpty();
        (await GetInventoryItemIdsAsync(seeded.Heroes[0].HeroId))
            .Should()
            .HaveCount(itemCountBefore);
    }

    [Fact]
    public async Task GrantEnemyLoot_OneInventoryFull_TheOtherHeroTakesTheWholeLoot()
    {
        // Arrange two heroes, the first one without any room.
        SeededEnemy seeded = await SeedAsync(heroCount: 2, fillInventory: true);

        // Act
        EnemyLootReply reply = await GrantAsync(
            CreateRequest(
                Guid.NewGuid(),
                Guid.NewGuid(),
                seeded.LootTableId,
                CombatResult.Won,
                seeded.Heroes[0],
                seeded.Heroes[1]
            )
        );

        // Assert: the loot is one, held by the hero with room; the full one has an empty reward
        // and is not named, since nothing was left behind for lack of room.
        reply.FullInventoryHeroIds.Should().BeEmpty();
        reply.HeroLoots.Should().HaveCount(2);
        reply
            .HeroLoots.Single(loot => loot.HeroId == seeded.Heroes[0].HeroId.ToString())
            .Items.Should()
            .BeEmpty();
        reply
            .HeroLoots.Single(loot => loot.HeroId == seeded.Heroes[1].HeroId.ToString())
            .Items.Should()
            .NotBeEmpty();
        (await GetInventoryItemIdsAsync(seeded.Heroes[1].HeroId)).Should().NotBeEmpty();
        (await GetRewardsAsync()).Should().HaveCount(2);
    }

    [Fact]
    public async Task GrantEnemyLoot_ReplayAfterTheLootTableWasRemoved_ReturnsThePersistedLoot()
    {
        // Arrange a first delivery, then the removal of the loot table.
        SeededEnemy seeded = await SeedAsync(heroCount: 1);
        GrantEnemyLootRequest request = CreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            seeded.LootTableId,
            CombatResult.Won,
            seeded.Heroes[0]
        );
        EnemyLootReply first = await GrantAsync(request);
        await using (AsyncServiceScope scope = Fixture.Services.CreateAsyncScope())
        {
            RewardDbContext dbContext = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
            await dbContext
                .LootTables.Where(table => table.Id == seeded.LootTableId)
                .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }

        // Act
        EnemyLootReply replay = await GrantAsync(request);

        // Assert
        HeroEnemyLoot replayedLoot = replay.HeroLoots.Should().ContainSingle().Subject;
        replayedLoot.AlreadyGranted.Should().BeTrue();
        replayedLoot.RewardId.Should().Be(first.HeroLoots[0].RewardId);
    }

    [Fact]
    public async Task GrantEnemyLoot_MalformedIdentifier_ReturnsInvalidArgument()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1);
        GrantEnemyLootRequest request = CreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            seeded.LootTableId,
            CombatResult.Won,
            seeded.Heroes[0]
        );
        request.RunId = "not-a-guid";

        // Act
        Func<Task> action = () => GrantAsync(request);

        // Assert
        await ShouldFailWithAsync(action, StatusCode.InvalidArgument);
    }

    [Theory]
    [InlineData("kind")]
    [InlineData("result")]
    [InlineData("status")]
    [InlineData("participant-hero")]
    public async Task GrantEnemyLoot_UnspecifiedOrMalformedField_ReturnsInvalidArgument(
        string field
    )
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1);
        GrantEnemyLootRequest request = CreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            seeded.LootTableId,
            CombatResult.Won,
            seeded.Heroes[0]
        );
        switch (field)
        {
            case "kind":
                request.EnemyKind = EnemyKind.Unspecified;
                break;
            case "result":
                request.CombatResult = CombatResult.Unspecified;
                break;
            case "status":
                request.Participants[0].Status = ParticipantStatus.Unspecified;
                break;
            default:
                request.Participants[0].HeroId = "not-a-guid";
                break;
        }

        // Act
        Func<Task> action = () => GrantAsync(request);

        // Assert
        await ShouldFailWithAsync(action, StatusCode.InvalidArgument);
    }

    [Fact]
    public async Task GrantEnemyLoot_RequestWithoutParticipants_ReturnsInvalidArgument()
    {
        // Arrange
        SeededEnemy seeded = await SeedAsync(heroCount: 1);
        GrantEnemyLootRequest request = CreateRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            seeded.LootTableId,
            CombatResult.Won
        );

        // Act
        Func<Task> action = () => GrantAsync(request);

        // Assert
        await ShouldFailWithAsync(action, StatusCode.InvalidArgument);
    }

    // Seeds the catalogue, reward sources, a monster loot table drawing two items from two
    // catalogue items, and one inventory per hero. The first hero inventory can be full.
    private async Task<SeededEnemy> SeedAsync(
        int heroCount,
        string lootTableSource = "MONSTER",
        bool fillInventory = false
    )
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var category = new Category
        {
            Id = Guid.NewGuid(),
            Label = "WEAPON",
            CreatedAt = now,
            UpdatedAt = now,
        };
        var rarity = new Rarity
        {
            Id = Guid.NewGuid(),
            Label = "Common",
            Color = "#FFFFFF",
            Rank = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        Item sword = CreateItem("Iron Sword", category, rarity, now);
        Item shield = CreateItem("Oak Shield", category, rarity, now);
        var table = new LootTable
        {
            Id = Guid.NewGuid(),
            Name = "Standard monster - Normal",
            Difficulty = "NORMAL",
            SourceType = lootTableSource,
            DrawCount = DrawCount,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var rule = new LootRarityRule
        {
            Id = Guid.NewGuid(),
            LootTable = table,
            Rarity = rarity,
            Weight = 1,
        };
        foreach (Item item in new[] { sword, shield })
        {
            rule.Entries.Add(
                new LootTableEntry
                {
                    Id = Guid.NewGuid(),
                    LootRarityRule = rule,
                    Item = item,
                    Weight = 1,
                    MinQuantity = 1,
                    MaxQuantity = 1,
                }
            );
        }
        table.RarityRules.Add(rule);

        List<SeededHero> heroes = Enumerable
            .Range(0, heroCount)
            .Select(_ => new SeededHero(Guid.NewGuid(), Guid.NewGuid(), ParticipantStatus.Active))
            .ToList();
        List<InventoryEntity> inventories = heroes
            .Select(
                (hero, index) =>
                    new InventoryEntity
                    {
                        Id = Guid.NewGuid(),
                        HeroId = hero.HeroId,
                        ItemCapacity = fillInventory && index == 0 ? 1 : 40,
                        PotionCapacity = 20,
                        CreatedAt = now,
                        UpdatedAt = now,
                    }
            )
            .ToList();

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext dbContext = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        dbContext.AddRange(category, rarity, sword, shield, table);
        dbContext.RewardSources.AddRange(
            CreateSource("MONSTER"),
            CreateSource("BOSS"),
            CreateSource("CHEST")
        );
        dbContext.Inventories.AddRange(inventories);
        if (fillInventory)
        {
            dbContext.ItemInstances.Add(
                new ItemInstance
                {
                    Id = Guid.NewGuid(),
                    Item = sword,
                    Inventory = inventories[0],
                    Status = ItemInstanceStatus.Available,
                    Quantity = 1,
                    CreatedAt = now,
                    UpdatedAt = now,
                }
            );
        }

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SeededEnemy(table.Id, [sword.Id, shield.Id], heroes);
    }

    private sealed record SeededEnemy(
        Guid LootTableId,
        IReadOnlyList<Guid> ItemIds,
        IReadOnlyList<SeededHero> Heroes
    );
}
