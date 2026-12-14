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
    public async Task GetSnapshot_ConcurrentInitialReadsReturnOneSessionAndTheSameRunItems()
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
        snapshot.Consumables.Should().ContainSingle().Which.Quantity.Should().Be(2);
        snapshots
            .Should()
            .OnlyContain(value =>
                value.Consumables[0].RunItemId == snapshot.Consumables[0].RunItemId
            );

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        (await db.RunInventorySessions.CountAsync(CancellationToken)).Should().Be(1);
        (await db.ItemSnapshots.CountAsync(CancellationToken)).Should().Be(2);
        (await db.EquipmentSnapshots.CountAsync(CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task GetSnapshot_EmptyInventoryReturnsAbsentWeaponAndEmptyConsumables()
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
    public async Task GetSnapshot_ClosedSessionReturnsFailedPrecondition()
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
    public async Task Consume_DecrementsOnlyTheRunAndReplaysOriginalQuantityAfterExhaustion()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();
        string runItemId = (await SnapshotAsync(client)).Consumables.Single().RunItemId;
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
        (await SnapshotAsync(client)).Consumables.Should().BeEmpty();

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
    public async Task Consume_RejectsWrongSessionAndKeyReuseForAnotherRunItem()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();
        var original = ConsumeRequest(
            (await SnapshotAsync(client)).Consumables.Single().RunItemId,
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
        wrongKey.RunItemId = otherSnapshot.Consumables.Single().RunItemId;
        wrongKey.IdempotencyKey = original.IdempotencyKey;
        await AssertStatusAsync(
            () => ConsumeAsync(client, wrongKey),
            StatusCode.FailedPrecondition
        );
        (await SnapshotAsync(client, runId: otherRun)).Consumables.Single().Quantity.Should().Be(2);
    }

    [Fact]
    public async Task GetSnapshot_ContinuesToUseRunStateWhenPermanentPileIsRemoved()
    {
        await SeedAsync();
        RewardCombatService.RewardCombatServiceClient client = Fixture.CreateCombatClient();
        string runItemId = (await SnapshotAsync(client)).Consumables.Single().RunItemId;

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var permanent = await db.ItemInstances.SingleAsync(
            item => item.Id == CombatInventorySeed.PotionInstanceId,
            CancellationToken
        );
        db.ItemInstances.Remove(permanent);
        await db.SaveChangesAsync(CancellationToken);

        var snapshot = await SnapshotAsync(client);
        snapshot.Consumables.Single().RunItemId.Should().Be(runItemId);
        (await ConsumeAsync(client, ConsumeRequest(runItemId, "detached")))
            .RemainingQuantity.Should()
            .Be(1);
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
