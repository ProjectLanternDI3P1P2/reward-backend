using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Persistence.Seeding;

public sealed class DataSeederTests
{
    [Fact]
    public async Task SeedAsync_EmptyDatabase_CreatesBrowsableInventoryDataOnlyOnce()
    {
        // Arrange
        await using RewardDbContext context = CreateInMemoryDbContext();

        // Act
        await DataSeeder.SeedAsync(context, TestContext.Current.CancellationToken);
        int itemInstancesAfterFirstSeed = await context.ItemInstances.CountAsync(
            TestContext.Current.CancellationToken
        );
        int lootTablesAfterFirstSeed = await context.LootTables.CountAsync(
            TestContext.Current.CancellationToken
        );
        await DataSeeder.SeedAsync(context, TestContext.Current.CancellationToken);

        // Assert
        (await context.Inventories.CountAsync(TestContext.Current.CancellationToken))
            .Should()
            .Be(4);
        (await context.Categories.CountAsync(TestContext.Current.CancellationToken)).Should().Be(7);
        (await context.Rarities.CountAsync(TestContext.Current.CancellationToken)).Should().Be(5);
        (await context.RewardSources.CountAsync(TestContext.Current.CancellationToken))
            .Should()
            .Be(3);
        (await context.Equipment.CountAsync(TestContext.Current.CancellationToken))
            .Should()
            .BeGreaterThan(0);
        (await context.ItemInstances.CountAsync(TestContext.Current.CancellationToken))
            .Should()
            .Be(itemInstancesAfterFirstSeed);

        // Assert all four floors and both difficulties are independently idempotent.
        (
            await context.RewardSources.CountAsync(
                source => source.Name == "CHEST",
                TestContext.Current.CancellationToken
            )
        )
            .Should()
            .Be(1);
        List<LootTable> lootTables = await context
            .LootTables.Include(table => table.RarityRules)
                .ThenInclude(rule => rule.Entries)
            .Where(table => table.SourceType == "CHEST" && table.Floor != null)
            .ToListAsync(TestContext.Current.CancellationToken);
        lootTables.Should().HaveCount(8);
        lootTables
            .Select(table => (table.Floor, table.Difficulty))
            .Should()
            .BeEquivalentTo(
                new (int?, string)[]
                {
                    (1, "NORMAL"),
                    (1, "HARD"),
                    (2, "NORMAL"),
                    (2, "HARD"),
                    (3, "NORMAL"),
                    (3, "HARD"),
                    (4, "NORMAL"),
                    (4, "HARD"),
                }
            );
        lootTables
            .Should()
            .OnlyContain(table => table.RarityRules.All(rule => rule.Entries.Count > 0));
        (await context.LootTables.CountAsync(TestContext.Current.CancellationToken))
            .Should()
            .Be(lootTablesAfterFirstSeed);

        // Assert marketplace listings are seeded with a mix of statuses and stay idempotent.
        List<MarketplaceListing> listings = await context.MarketplaceListings.ToListAsync(
            TestContext.Current.CancellationToken
        );
        listings.Should().NotBeEmpty();
        listings.Should().Contain(listing => listing.Status == MarketplaceListingStatus.Active);
        int marketplaceListingsAfterFirstSeed = listings.Count;
        await DataSeeder.SeedAsync(context, TestContext.Current.CancellationToken);
        (await context.MarketplaceListings.CountAsync(TestContext.Current.CancellationToken))
            .Should()
            .Be(marketplaceListingsAfterFirstSeed);
    }

    [Fact]
    public async Task SeedAsync_RegistersEachConsumableOncePerLootTableAndKeepsBossEquipment()
    {
        await using RewardDbContext context = CreateInMemoryDbContext();
        CancellationToken token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedAsync(context, token);
        await DataSeeder.SeedAsync(context, token);

        Guid[] expectedIds =
        [
            ConsumableCatalogueSeed.HealthPotionId,
            ConsumableCatalogueSeed.ManaPotionId,
            ConsumableCatalogueSeed.RegenerationPotionId,
            ConsumableCatalogueSeed.StrengthVialId,
            ConsumableCatalogueSeed.ProtectionVialId,
        ];
        List<ItemEffect> effects = await context.ItemEffects.ToListAsync(token);
        effects.Select(effect => effect.ItemId).Should().BeEquivalentTo(expectedIds);
        effects.Should().OnlyContain(effect => effect.ValueType == CombatModifierType.Percent);

        List<LootTable> tables = await context
            .LootTables.Include(table => table.RarityRules)
                .ThenInclude(rule => rule.Entries)
                    .ThenInclude(entry => entry.Item)
                        .ThenInclude(item => item.Category)
            .ToListAsync(token);
        tables.Should().HaveCount(10);
        tables
            .Single(table => table.Id == ConsumableLootSeed.MonsterLootTableId)
            .SourceType.Should()
            .Be("MONSTER");
        var bossTable = tables.Single(table => table.Id == ConsumableLootSeed.BossLootTableId);
        bossTable.SourceType.Should().Be("BOSS");
        bossTable
            .RarityRules.SelectMany(rule => rule.Entries)
            .Should()
            .Contain(entry =>
                entry.Item.Rarity.Rank >= 3
                && entry.Item.Category.Label != "POTION"
                && entry.Item.Category.Label != "VIAL"
            );

        foreach (LootTable table in tables)
        {
            var consumables = table
                .RarityRules.SelectMany(rule => rule.Entries)
                .Where(entry => expectedIds.Contains(entry.ItemId))
                .ToDictionary(entry => entry.ItemId);
            consumables.Keys.Should().BeEquivalentTo(expectedIds);
            consumables[ConsumableCatalogueSeed.HealthPotionId]
                .Weight.Should()
                .BeGreaterThan(consumables[ConsumableCatalogueSeed.StrengthVialId].Weight);
        }
    }

    private static RewardDbContext CreateInMemoryDbContext() =>
        new(
            new DbContextOptionsBuilder<RewardDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options
        );
}
