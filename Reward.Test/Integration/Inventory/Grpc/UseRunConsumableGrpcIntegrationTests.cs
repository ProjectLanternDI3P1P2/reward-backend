using FluentAssertions;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reward.Contracts.V1;
using Reward.Domain.Enums;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;
using EffectCode = Reward.Contracts.V1.ConsumableEffectCode;

namespace Reward.Test.Integration.Inventory.Grpc;

public sealed class UseRunConsumableGrpcIntegrationTests(InventoryGrpcFixture fixture)
    : InventoryGrpcTestBase(fixture)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private static readonly ConsumableEffect HealthEffect = new()
    {
        EffectCode = EffectCode.ConsumableEffectRestoreHp,
        ValueType = ModifierType.Percent,
        Value = 25,
    };

    [Fact]
    public async Task UseRunConsumable_WithAUsefulPotion_TakesOneUnitEvenWhenRetried()
    {
        await SeedAsync();
        UseRunConsumableRequest request = HealthPotion("drink");

        UseRunConsumableReply first = await UseAsync(request);
        // The hero may be healed since: a replay must still tell what the potion gave.
        request.UsefulEffects.Clear();
        UseRunConsumableReply retry = await UseAsync(request);

        first
            .Should()
            .Be(
                new UseRunConsumableReply
                {
                    ItemInstanceId = request.ItemInstanceId,
                    RemainingQuantity = 1,
                    Effects = { HealthEffect },
                }
            );
        retry.AlreadyUsed.Should().BeTrue();
        retry.RemainingQuantity.Should().Be(1);
        retry.Effects.Should().Equal(HealthEffect);
        (await QuantityAsync(CombatInventorySeed.HealthPotionInstanceId)).Should().Be(1);
    }

    [Fact]
    public async Task UseRunConsumable_ReplayAfterTheLastUnit_ReturnsTheSameEffects()
    {
        await SeedAsync();
        UseRunConsumableRequest request = Request(
            CombatInventorySeed.StrengthVialInstanceId,
            "last",
            EffectCode.ConsumableEffectBuffAttack
        );

        UseRunConsumableReply[] atOnce = await Task.WhenAll(UseAsync(request), UseAsync(request));
        UseRunConsumableReply later = await UseAsync(request);

        atOnce.Select(reply => reply.AlreadyUsed).Should().BeEquivalentTo([false, true]);
        atOnce
            .Append(later)
            .Should()
            .OnlyContain(reply =>
                reply.ItemInstanceId == request.ItemInstanceId
                && reply.RemainingQuantity == 0
                && reply.Effects.Single().EffectCode == EffectCode.ConsumableEffectBuffAttack
                && reply.Effects.Single().DurationTurns == 3
            );
        (await QuantityAsync(CombatInventorySeed.StrengthVialInstanceId)).Should().BeNull();
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        (await db.OutboxMessages.CountAsync(CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task UseRunConsumable_WithoutUsefulEffect_RefusesAndKeepsThePotion()
    {
        await SeedAsync();
        UseRunConsumableRequest request = Request(
            CombatInventorySeed.HealthPotionInstanceId,
            "useless",
            EffectCode.ConsumableEffectRestoreMana
        );

        RpcException refusal = await AssertRefusedAsync(request, StatusCode.FailedPrecondition);

        refusal.Status.Detail.Should().Be("This item would have no effect now.");
        (await QuantityAsync(CombatInventorySeed.HealthPotionInstanceId)).Should().Be(2);

        // The refusal did not use up the key.
        request.UsefulEffects.Add(EffectCode.ConsumableEffectRestoreHp);
        (await UseAsync(request)).AlreadyUsed.Should().BeFalse();
    }

    [Fact]
    public async Task UseRunConsumable_WithAnItemThatCannotBeUsed_ConsumesNothing()
    {
        await SeedAsync();
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await db
            .ItemInstances.Where(item => item.Id == CombatInventorySeed.HealthPotionInstanceId)
            .ExecuteUpdateAsync(
                item => item.SetProperty(x => x.Status, ItemInstanceStatus.Reserved),
                CancellationToken
            );

        await AssertRefusedAsync(HealthPotion("reserved"), StatusCode.FailedPrecondition);
        await AssertRefusedAsync(
            Request(CombatInventorySeed.WeaponInstanceId, "weapon"),
            StatusCode.FailedPrecondition
        );
        await AssertRefusedAsync(Request(Guid.NewGuid(), "unknown"), StatusCode.NotFound);

        (await QuantityAsync(CombatInventorySeed.HealthPotionInstanceId)).Should().Be(2);
        (await QuantityAsync(CombatInventorySeed.WeaponInstanceId)).Should().Be(1);
        (await db.ConsumableUses.CountAsync(CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task UseRunConsumable_WithAKeyOfAnotherUse_GivesNoEffect()
    {
        await SeedAsync();
        await UseAsync(HealthPotion("shared"));
        UseRunConsumableRequest otherHero = HealthPotion("shared");
        otherHero.HeroId = Guid.NewGuid().ToString();

        await AssertRefusedAsync(otherHero, StatusCode.FailedPrecondition);
        await AssertRefusedAsync(
            Request(
                CombatInventorySeed.StrengthVialInstanceId,
                "shared",
                EffectCode.ConsumableEffectBuffAttack
            ),
            StatusCode.FailedPrecondition
        );
    }

    [Fact]
    public async Task UseRunConsumable_WithInvalidInput_ReturnsInvalidArgument()
    {
        UseRunConsumableRequest badHero = HealthPotion("drink");
        badHero.HeroId = "hero";

        await AssertRefusedAsync(badHero, StatusCode.InvalidArgument);
        await AssertRefusedAsync(HealthPotion(""), StatusCode.InvalidArgument);
        await AssertRefusedAsync(
            Request(
                CombatInventorySeed.HealthPotionInstanceId,
                "unspecified",
                EffectCode.ConsumableEffectUnspecified
            ),
            StatusCode.InvalidArgument
        );
    }

    private static UseRunConsumableRequest HealthPotion(string key) =>
        Request(
            CombatInventorySeed.HealthPotionInstanceId,
            key,
            EffectCode.ConsumableEffectRestoreHp
        );

    private static UseRunConsumableRequest Request(
        Guid itemInstanceId,
        string key,
        params EffectCode[] usefulEffects
    ) =>
        new()
        {
            HeroId = CombatInventorySeed.HeroId.ToString(),
            ItemInstanceId = itemInstanceId.ToString(),
            IdempotencyKey = key,
            UsefulEffects = { usefulEffects },
        };

    private Task<UseRunConsumableReply> UseAsync(UseRunConsumableRequest request) =>
        Fixture
            .CreateClient()
            .UseRunConsumableAsync(request, cancellationToken: CancellationToken)
            .ResponseAsync;

    private async Task<RpcException> AssertRefusedAsync(
        UseRunConsumableRequest request,
        StatusCode status
    )
    {
        Func<Task> use = () => UseAsync(request);
        RpcException refusal = (await use.Should().ThrowAsync<RpcException>()).Which;
        refusal.StatusCode.Should().Be(status);
        return refusal;
    }

    private async Task<int?> QuantityAsync(Guid itemInstanceId)
    {
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        return await db
            .ItemInstances.Where(item => item.Id == itemInstanceId)
            .Select(item => (int?)item.Quantity)
            .SingleOrDefaultAsync(CancellationToken);
    }

    private async Task SeedAsync()
    {
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        await DataSeeder.SeedAsync(
            scope.ServiceProvider.GetRequiredService<RewardDbContext>(),
            CancellationToken
        );
    }
}
