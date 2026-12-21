using FluentAssertions;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reward.Contracts.V1;
using Reward.Domain.Entities;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;
using EffectCode = Reward.Contracts.V1.ConsumableEffectCode;

namespace Reward.Test.Integration.Inventory.Grpc;

public sealed class RefillRunFlasksGrpcIntegrationTests(InventoryGrpcFixture fixture)
    : InventoryGrpcTestBase(fixture)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RefillRunFlasks_OncePerRun_AndAnEmptyFlaskStaysUntilTheNextRun()
    {
        await SeedAsync();
        string firstRun = Guid.NewGuid().ToString();

        // Entering a run fills the flask; entering it again changes nothing.
        (await RefillAsync(firstRun)).Refilled.Should().BeTrue();
        (await RefillAsync(firstRun)).Refilled.Should().BeFalse();
        Guid flaskId = await LifeFlaskInstanceIdAsync();
        (await QuantityAsync(flaskId)).Should().Be(4);

        // Drunk to the last charge, the flask stays in the bag, empty, and cannot be drunk.
        for (int charge = 0; charge < 4; charge++)
        {
            await DrinkAsync(flaskId, $"drink-{charge}");
        }
        (await QuantityAsync(flaskId)).Should().Be(0);
        Func<Task> drinkEmpty = () => DrinkAsync(flaskId, "drink-empty");
        (await drinkEmpty.Should().ThrowAsync<RpcException>())
            .Which.StatusCode.Should()
            .Be(StatusCode.FailedPrecondition);

        // The next run gives the charges back.
        (await RefillAsync(Guid.NewGuid().ToString())).Refilled.Should().BeTrue();
        (await QuantityAsync(flaskId)).Should().Be(4);
    }

    [Fact]
    public async Task RefillRunFlasks_WithInvalidInput_ReturnsInvalidArgument()
    {
        await SeedAsync();

        Func<Task> refill = () =>
            Fixture
                .CreateClient()
                .RefillRunFlasksAsync(
                    new RefillRunFlasksRequest
                    {
                        HeroId = "not-a-guid",
                        RunId = Guid.NewGuid().ToString(),
                        ClassCode = "warrior",
                    },
                    cancellationToken: CancellationToken
                )
                .ResponseAsync;

        (await refill.Should().ThrowAsync<RpcException>())
            .Which.StatusCode.Should()
            .Be(StatusCode.InvalidArgument);
    }

    private Task<RefillRunFlasksReply> RefillAsync(string runId) =>
        Fixture
            .CreateClient()
            .RefillRunFlasksAsync(
                new RefillRunFlasksRequest
                {
                    HeroId = CombatInventorySeed.HeroId.ToString(),
                    RunId = runId,
                    ClassCode = "warrior",
                },
                cancellationToken: CancellationToken
            )
            .ResponseAsync;

    private Task<UseRunConsumableReply> DrinkAsync(Guid itemInstanceId, string key) =>
        Fixture
            .CreateClient()
            .UseRunConsumableAsync(
                new UseRunConsumableRequest
                {
                    HeroId = CombatInventorySeed.HeroId.ToString(),
                    ItemInstanceId = itemInstanceId.ToString(),
                    IdempotencyKey = key,
                    UsefulEffects = { EffectCode.ConsumableEffectRestoreHp },
                },
                cancellationToken: CancellationToken
            )
            .ResponseAsync;

    private async Task<Guid> LifeFlaskInstanceIdAsync()
    {
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        return await db
            .ItemInstances.Where(item =>
                item.ItemId == Flasks.LifeFlaskId
                && item.Inventory.HeroId == CombatInventorySeed.HeroId
            )
            .Select(item => item.Id)
            .SingleAsync(CancellationToken);
    }

    private async Task<int> QuantityAsync(Guid itemInstanceId)
    {
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        return await db
            .ItemInstances.Where(item => item.Id == itemInstanceId)
            .Select(item => item.Quantity)
            .SingleAsync(CancellationToken);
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
