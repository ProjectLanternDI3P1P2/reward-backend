using FluentAssertions;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Reward.Contracts.V1;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Integration.ChestLoot.Grpc;

/// <summary>A deployed database is migrated but empty: opening a chest must still work.</summary>
public sealed class CatalogueInitializerIntegrationTests(ChestLootGrpcFixture fixture)
    : ChestLootGrpcTestBase(fixture)
{
    [Fact]
    public async Task MigratedOnlyDatabase_RefusesEveryChest_UntilTheCatalogueIsInitialized()
    {
        RewardLootService.RewardLootServiceClient client = Fixture.CreateClient();
        Func<Task> openBefore = async () => await OpenChestAsync(client, floor: 1);
        (await openBefore.Should().ThrowAsync<RpcException>())
            .Which.StatusCode.Should()
            .Be(StatusCode.NotFound);

        using CatalogueInitializer initializer = CreateInitializer();
        await initializer.StartAsync(TestContext.Current.CancellationToken);
        await initializer.ExecuteTask!;

        for (int floor = 1; floor <= 4; floor++)
        {
            ChestLootReply reply = await OpenChestAsync(client, floor);
            reply.Items.Should().NotBeEmpty($"floor {floor} has a loot table");
        }
    }

    [Fact]
    public async Task Initialize_ConcurrentReplicasAndRestarts_AddTheCatalogueOnceWithoutPlayerData()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        using CatalogueInitializer initializer = CreateInitializer();

        await Task.WhenAll(
            initializer.InitializeAsync(token),
            initializer.InitializeAsync(token),
            initializer.InitializeAsync(token)
        );

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext context = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        (await context.LootTables.CountAsync(token)).Should().Be(10);
        (await context.Categories.CountAsync(token)).Should().Be(10); // Includes bows, spears and halberds.
        (await context.Rarities.CountAsync(token)).Should().Be(5);
        (await context.EquipmentSlots.CountAsync(token)).Should().Be(5);
        (await context.Modifiers.AnyAsync(token)).Should().BeTrue();
        (await context.Inventories.AnyAsync(token)).Should().BeFalse();
        (await context.MarketplaceListings.AnyAsync(token)).Should().BeFalse();
    }

    private CatalogueInitializer CreateInitializer() =>
        new(
            Fixture.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<CatalogueInitializer>.Instance
        );

    private static async Task<ChestLootReply> OpenChestAsync(
        RewardLootService.RewardLootServiceClient client,
        int floor
    ) =>
        await client.GenerateChestLootAsync(
            new GenerateChestLootRequest
            {
                CommandId = Guid.NewGuid().ToString(),
                DungeonRunId = Guid.NewGuid().ToString(),
                ChestId = Guid.NewGuid().ToString(),
                Floor = floor,
                Difficulty = "NORMAL",
            },
            cancellationToken: TestContext.Current.CancellationToken
        );
}
