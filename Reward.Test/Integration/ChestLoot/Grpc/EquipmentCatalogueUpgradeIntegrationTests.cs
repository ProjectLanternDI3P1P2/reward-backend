using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Integration.ChestLoot.Grpc;

public sealed class EquipmentCatalogueUpgradeIntegrationTests(ChestLootGrpcFixture fixture)
    : ChestLootGrpcTestBase(fixture)
{
    [Fact]
    public async Task UpgradeFromPreviousSchema_PreservesOwnedItemsAndHistoricalRewards()
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = Fixture.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var now = DateTimeOffset.UtcNow;
        var categories = RewardFakeDataGenerator.CreateCategories(now);
        var rarities = RewardFakeDataGenerator.CreateRarities(now);
        context.Categories.AddRange(categories);
        context.Rarities.AddRange(rarities);
        var oldItems = RewardFakeDataGenerator.GenerateLegacyItems(categories, rarities, now);
        context.Items.AddRange(oldItems);
        Item oldItem = oldItems.First(x =>
            categories.Single(c => c.Id == x.CategoryId).Label == "WEAPON"
        );
        string originalName = oldItem.Name;
        var inventory = Reward.Domain.Entities.Inventory.CreateEmpty(Guid.NewGuid(), now);
        var instance = new ItemInstance
        {
            Id = Guid.NewGuid(),
            Item = oldItem,
            ItemId = oldItem.Id,
            Inventory = inventory,
            InventoryId = inventory.Id,
            Status = ItemInstanceStatus.Available,
            Quantity = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.ItemInstances.Add(instance);
        var source = RewardFakeDataGenerator.CreateRewardSources().First();
        var reward = new Reward.Domain.Entities.Reward
        {
            Id = Guid.NewGuid(),
            HeroId = inventory.HeroId,
            RewardSource = source,
            RewardSourceId = source.Id,
            Type = RewardType.Item,
            RewardKey = $"catalogue-upgrade:{Guid.NewGuid():N}",
            Status = RewardStatus.Applied,
            CreatedAt = now,
        };
        var receipt = new RewardItem
        {
            Id = Guid.NewGuid(),
            Reward = reward,
            RewardId = reward.Id,
            Item = oldItem,
            ItemId = oldItem.Id,
            ItemInstance = instance,
            ItemInstanceId = instance.Id,
            ItemNameSnapshot = originalName,
            ItemRaritySnapshot = rarities.Single(x => x.Id == oldItem.RarityId).Label,
            Quantity = 1,
            CreatedAt = now,
        };
        context.RewardItems.Add(receipt);
        await context.SaveChangesAsync(token);

        // Strip the new columns to reproduce a database at the previous deployed schema,
        // then run the exact additive migration against rows with live foreign keys.
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261224150837_RewardReliability", token);
        context.ChangeTracker.Clear();
        await migrator.MigrateAsync(cancellationToken: token);
        await DataSeeder.SeedCatalogueAsync(context, token);
        await DataSeeder.SeedCatalogueAsync(context, token);
        context.ChangeTracker.Clear();

        var kept = await context
            .ItemInstances.Include(x => x.Item)
            .SingleAsync(x => x.Id == instance.Id, token);
        (kept.ItemId, kept.InventoryId, kept.Quantity, kept.Status)
            .Should()
            .Be((oldItem.Id, inventory.Id, 1, ItemInstanceStatus.Available));
        kept.Item.Name.Should().NotBe(originalName);
        kept.Item.VisualKey.Should().NotBeNullOrEmpty();
        (await context.Items.CountAsync(x => oldItems.Select(i => i.Id).Contains(x.Id), token))
            .Should()
            .Be(40);
        var history = await context.RewardItems.SingleAsync(x => x.Id == receipt.Id, token);
        history.ItemNameSnapshot.Should().Be(originalName);
        history.ItemTypeSnapshot.Should().Be("WEAPON");
        history.ItemVisualKeySnapshot.Should().Be(kept.Item.VisualKey);
        (history.ItemId, history.ItemInstanceId, history.Quantity)
            .Should()
            .Be((oldItem.Id, (Guid?)instance.Id, 1));
    }
}
