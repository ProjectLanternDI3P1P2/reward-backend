using FluentAssertions;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reward.Contracts.V1;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Integration.Inventory.Grpc;

public sealed class CombatInventoryGrpcIntegrationTests(InventoryGrpcFixture fixture)
    : InventoryGrpcTestBase(fixture)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetCombatInventorySnapshot_WithConcurrentInitialReads_CreatesOneSession()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();

        CombatInventorySnapshot[] snapshots = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => SnapshotAsync(client))
        );

        CombatInventorySnapshot snapshot = snapshots[0];
        snapshot
            .ActiveWeapon.ItemInstanceId.Should()
            .Be(CombatInventorySeed.WeaponInstanceId.ToString());
        snapshot.ActiveWeapon.BaseDamage.Should().Be(20);
        Guid.TryParse(snapshot.ActiveWeapon.RunItemId, out _).Should().BeTrue();
        snapshot
            .ActiveWeapon.Modifiers.Should()
            .BeEquivalentTo(
                new[]
                {
                    new WeaponModifier
                    {
                        Stat = ModifierStat.Attack,
                        Type = ModifierType.Flat,
                        Value = 3,
                    },
                    new WeaponModifier
                    {
                        Stat = ModifierStat.Attack,
                        Type = ModifierType.Percent,
                        Value = 10,
                    },
                }
            );
        snapshot.EquipmentModifiers.Should().BeEmpty();
        snapshot.CapturedAt.Should().NotBeNull();
        snapshot.Consumables.Should().HaveCount(3);
        TrainingPotion(snapshot).Quantity.Should().Be(2);
        snapshots
            .Should()
            .OnlyContain(value =>
                TrainingPotion(value).RunItemId == TrainingPotion(snapshot).RunItemId
            );

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        (await db.RunInventorySessions.CountAsync(CancellationToken)).Should().Be(1);
        (await db.ItemSnapshots.CountAsync(CancellationToken)).Should().Be(4);
        (await db.EquipmentSnapshots.CountAsync(CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task GetCombatInventorySnapshot_WithEmptyInventory_ReturnsEmptySnapshot()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var emptyHero = new Reward.Domain.Entities.Inventory
        {
            Id = Guid.NewGuid(),
            HeroId = Guid.NewGuid(),
            ItemCapacity = 40,
            PotionCapacity = 20,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.Inventories.Add(emptyHero);
        await db.SaveChangesAsync(CancellationToken);

        CombatInventorySnapshot snapshot = await SnapshotAsync(client, emptyHero.HeroId);

        snapshot.ActiveWeapon.Should().BeNull();
        snapshot.Consumables.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCombatInventorySnapshot_HeroWithoutBag_CreatesOneEvenWhenAskedAtOnce()
    {
        Guid heroId = Guid.NewGuid();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();

        CombatInventorySnapshot[] snapshots = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => SnapshotAsync(client, heroId))
        );
        CombatInventorySnapshot nextRun = await SnapshotAsync(client, heroId, Guid.NewGuid());

        snapshots
            .Append(nextRun)
            .Should()
            .OnlyContain(snapshot =>
                snapshot.HeroId == heroId.ToString()
                && snapshot.ActiveWeapon == null
                && snapshot.Consumables.Count == 0
            );
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        (await db.Inventories.CountAsync(bag => bag.HeroId == heroId, CancellationToken))
            .Should()
            .Be(1);
    }

    [Fact]
    public async Task GetCombatInventorySnapshot_WithClosedSession_ReturnsFailedPrecondition()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();
        await SnapshotAsync(client);

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var session = await db.RunInventorySessions.SingleAsync(CancellationToken);
        session.ClosedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(CancellationToken);

        await AssertStatusAsync(() => SnapshotAsync(client), StatusCode.FailedPrecondition);
    }

    [Fact]
    public async Task ConsumeCombatConsumable_WithExhaustedStack_ReplaysOriginalResult()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();
        string runItemId = TrainingPotion(await SnapshotAsync(client)).RunItemId;
        var first = ConsumeRequest(runItemId, "first");
        var second = ConsumeRequest(runItemId, "second");

        ConsumeCombatConsumableReply[] sameKey = await Task.WhenAll(
            ConsumeAsync(client, first),
            ConsumeAsync(client, first)
        );
        sameKey
            .Should()
            .OnlyContain(result => result.RemainingQuantity == 1 && result.RunItemId == runItemId);
        (await ConsumeAsync(client, second)).RemainingQuantity.Should().Be(0);
        (await ConsumeAsync(client, first)).Should().Be(sameKey[0]);
        await AssertStatusAsync(
            () => ConsumeAsync(client, ConsumeRequest(runItemId, "third")),
            StatusCode.FailedPrecondition
        );
        (await SnapshotAsync(client))
            .Consumables.Should()
            .NotContain(item => item.RunItemId == runItemId);

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var permanent = await db.ItemInstances.SingleAsync(
            item => item.Id == CombatInventorySeed.PotionInstanceId,
            CancellationToken
        );
        permanent.Quantity.Should().Be(2);
        (await db.RunConsumableUses.CountAsync(CancellationToken)).Should().Be(2);
    }

    [Fact]
    public async Task ConsumeCombatConsumable_WithWrongSessionOrItem_RejectsRequest()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();
        var original = ConsumeRequest(
            TrainingPotion(await SnapshotAsync(client)).RunItemId,
            "shared"
        );
        await ConsumeAsync(client, original);

        Guid otherRun = Guid.NewGuid();
        var otherSnapshot = await SnapshotAsync(client, runId: otherRun);
        var wrongItem = original.Clone();
        wrongItem.RunId = otherRun.ToString();
        wrongItem.IdempotencyKey = "other";
        await AssertStatusAsync(
            () => ConsumeAsync(client, wrongItem),
            StatusCode.FailedPrecondition
        );

        var wrongKey = wrongItem.Clone();
        wrongKey.RunItemId = TrainingPotion(otherSnapshot).RunItemId;
        wrongKey.IdempotencyKey = original.IdempotencyKey;
        await AssertStatusAsync(
            () => ConsumeAsync(client, wrongKey),
            StatusCode.FailedPrecondition
        );
        TrainingPotion(await SnapshotAsync(client, runId: otherRun)).Quantity.Should().Be(2);
    }

    [Fact]
    public async Task GetCombatInventorySnapshot_WithRemovedPermanentPile_PreservesRunItem()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();
        string runItemId = TrainingPotion(await SnapshotAsync(client)).RunItemId;

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var permanent = await db.ItemInstances.SingleAsync(
            item => item.Id == CombatInventorySeed.PotionInstanceId,
            CancellationToken
        );
        db.ItemInstances.Remove(permanent);
        await db.SaveChangesAsync(CancellationToken);

        var snapshot = await SnapshotAsync(client);
        TrainingPotion(snapshot).RunItemId.Should().Be(runItemId);
        (await ConsumeAsync(client, ConsumeRequest(runItemId, "detached")))
            .RemainingQuantity.Should()
            .Be(1);
    }

    [Fact]
    public async Task GetCombatInventorySnapshot_WithCatalogueEffects_ReportsEffectsOnEveryRead()
    {
        await SeedAsync();
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        Guid inventoryId = await db
            .Inventories.Where(item => item.HeroId == CombatInventorySeed.HeroId)
            .Select(item => item.Id)
            .SingleAsync(CancellationToken);
        Guid[] additionalItems =
        [
            ConsumableCatalogueSeed.ManaPotionId,
            ConsumableCatalogueSeed.RegenerationPotionId,
            ConsumableCatalogueSeed.ProtectionVialId,
        ];
        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.ItemInstances.AddRange(
            additionalItems.Select(itemId => new Reward.Domain.Entities.ItemInstance
            {
                Id = Guid.NewGuid(),
                InventoryId = inventoryId,
                ItemId = itemId,
                Quantity = 1,
                Status = Reward.Domain.Enums.ItemInstanceStatus.Available,
                CreatedAt = now,
                UpdatedAt = now,
            })
        );
        await db.SaveChangesAsync(CancellationToken);

        var client = Fixture.CreateCombatClient();
        var first = await SnapshotAsync(client);
        var second = await SnapshotAsync(client);

        foreach (CombatInventorySnapshot snapshot in new[] { first, second })
        {
            AssertEffect(
                snapshot,
                ConsumableCatalogueSeed.HealthPotionId,
                ConsumableEffectCode.ConsumableEffectRestoreHp,
                ModifierType.Percent,
                25,
                0
            );
            AssertEffect(
                snapshot,
                ConsumableCatalogueSeed.ManaPotionId,
                ConsumableEffectCode.ConsumableEffectRestoreMana,
                ModifierType.Percent,
                25,
                0
            );
            AssertEffect(
                snapshot,
                ConsumableCatalogueSeed.RegenerationPotionId,
                ConsumableEffectCode.ConsumableEffectRegenHp,
                ModifierType.Percent,
                10,
                3
            );
            AssertEffect(
                snapshot,
                ConsumableCatalogueSeed.StrengthVialId,
                ConsumableEffectCode.ConsumableEffectBuffAttack,
                ModifierType.Percent,
                20,
                3
            );
            AssertEffect(
                snapshot,
                ConsumableCatalogueSeed.ProtectionVialId,
                ConsumableEffectCode.ConsumableEffectBuffDefense,
                ModifierType.Percent,
                20,
                3
            );
            snapshot.Consumables.Should().HaveCount(6);
            TrainingPotion(snapshot).Effects.Should().BeEmpty();
        }
    }

    private static void AssertEffect(
        CombatInventorySnapshot snapshot,
        Guid itemId,
        ConsumableEffectCode code,
        ModifierType type,
        double value,
        int durationTurns
    )
    {
        snapshot
            .Consumables.Single(item => item.ItemId == itemId.ToString())
            .Effects.Should()
            .ContainSingle()
            .Which.Should()
            .Be(
                new ConsumableEffect
                {
                    EffectCode = code,
                    ValueType = type,
                    Value = value,
                    DurationTurns = durationTurns,
                }
            );
    }

    private static CombatConsumable TrainingPotion(CombatInventorySnapshot snapshot) =>
        snapshot.Consumables.Single(item =>
            item.ItemId == CombatInventorySeed.PotionItemId.ToString()
        );

    [Fact]
    public async Task ConsumeCombatConsumable_WithSameKeyAcrossTwoHeroes_DebitsOnlyOneInventory()
    {
        await SeedAsync();
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        Guid secondHeroId = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.Inventories.Add(
            new Reward.Domain.Entities.Inventory
            {
                Id = Guid.NewGuid(),
                HeroId = secondHeroId,
                ItemCapacity = Reward.Domain.Entities.Inventory.MaximumItemSlots,
                PotionCapacity = Reward.Domain.Entities.Inventory.MaximumPotionSlots,
                CreatedAt = now,
                UpdatedAt = now,
                ItemInstances =
                [
                    new Reward.Domain.Entities.ItemInstance
                    {
                        Id = Guid.NewGuid(),
                        ItemId = CombatInventorySeed.PotionItemId,
                        Quantity = 2,
                        Status = Reward.Domain.Enums.ItemInstanceStatus.Available,
                        CreatedAt = now,
                        UpdatedAt = now,
                    },
                ],
            }
        );
        await db.SaveChangesAsync(CancellationToken);

        var client = Fixture.CreateCombatClient();
        var first = ConsumeRequest(
            TrainingPotion(await SnapshotAsync(client)).RunItemId,
            "shared-across-heroes"
        );
        var second = ConsumeRequest(
            TrainingPotion(await SnapshotAsync(client, secondHeroId)).RunItemId,
            first.IdempotencyKey
        );
        second.HeroId = secondHeroId.ToString();

        StatusCode[] statuses = await Task.WhenAll(TryConsumeAsync(first), TryConsumeAsync(second));

        statuses.Should().BeEquivalentTo([StatusCode.OK, StatusCode.FailedPrecondition]);
        int firstQuantity = TrainingPotion(await SnapshotAsync(client)).Quantity;
        int secondQuantity = TrainingPotion(await SnapshotAsync(client, secondHeroId)).Quantity;
        new[] { firstQuantity, secondQuantity }.Should().BeEquivalentTo([1, 2]);
        (await db.RunConsumableUses.CountAsync(CancellationToken)).Should().Be(1);

        async Task<StatusCode> TryConsumeAsync(ConsumeCombatConsumableRequest request)
        {
            try
            {
                await ConsumeAsync(client, request);
                return StatusCode.OK;
            }
            catch (RpcException exception)
            {
                return exception.StatusCode;
            }
        }
    }

    private async Task SeedAsync()
    {
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        await DataSeeder.SeedAsync(
            scope.ServiceProvider.GetRequiredService<RewardDbContext>(),
            CancellationToken
        );
    }

    private static Task<CombatInventorySnapshot> SnapshotAsync(
        RewardCombatService.RewardCombatServiceClient client,
        Guid? heroId = null,
        Guid? runId = null
    ) =>
        client
            .GetCombatInventorySnapshotAsync(
                new GetCombatInventorySnapshotRequest
                {
                    HeroId = (heroId ?? CombatInventorySeed.HeroId).ToString(),
                    RunId = (runId ?? CombatInventorySeed.RunId).ToString(),
                },
                cancellationToken: CancellationToken
            )
            .ResponseAsync;

    private static ConsumeCombatConsumableRequest ConsumeRequest(string runItemId, string key) =>
        new()
        {
            HeroId = CombatInventorySeed.HeroId.ToString(),
            RunId = CombatInventorySeed.RunId.ToString(),
            RunItemId = runItemId,
            IdempotencyKey = key,
        };

    private static Task<ConsumeCombatConsumableReply> ConsumeAsync(
        RewardCombatService.RewardCombatServiceClient client,
        ConsumeCombatConsumableRequest request
    ) =>
        client
            .ConsumeCombatConsumableAsync(request, cancellationToken: CancellationToken)
            .ResponseAsync;

    private static async Task AssertStatusAsync(Func<Task> action, StatusCode status)
    {
        RpcException exception = (await action.Should().ThrowAsync<RpcException>()).Which;
        exception.StatusCode.Should().Be(status);
    }
}
