using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;
using Reward.Infrastructure.Services;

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
        (await context.Categories.CountAsync(TestContext.Current.CancellationToken))
            .Should()
            .Be(10);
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
    public async Task SeedAsync_RegistersEachConsumableOncePerLootTableButNoFlaskAndKeepsBossEquipment()
    {
        await using RewardDbContext context = CreateInMemoryDbContext();
        CancellationToken token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedAsync(context, token);
        await DataSeeder.SeedAsync(context, token);

        Guid[] lootedIds =
        [
            ConsumableCatalogueSeed.HealthPotionId,
            ConsumableCatalogueSeed.ManaPotionId,
            ConsumableCatalogueSeed.RegenerationPotionId,
            ConsumableCatalogueSeed.StrengthVialId,
            ConsumableCatalogueSeed.ProtectionVialId,
        ];
        Guid[] flaskIds =
        [
            ConsumableCatalogueSeed.LifeFlaskId,
            ConsumableCatalogueSeed.MoonlightFlaskId,
        ];
        Guid[] expectedIds = [.. lootedIds, .. flaskIds];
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
            // The flasks come back at each entry: no table drops them.
            consumables.Keys.Should().BeEquivalentTo(lootedIds);
            consumables[ConsumableCatalogueSeed.HealthPotionId]
                .Weight.Should()
                .BeGreaterThan(consumables[ConsumableCatalogueSeed.StrengthVialId].Weight);
        }
    }

    [Fact]
    public async Task SeedAsync_ExistingDatabase_FillsEmptyDescriptionsAndSetsLootLevelsByRarity()
    {
        // Arrange a database seeded before items had a description or a level by rarity.
        await using RewardDbContext context = CreateInMemoryDbContext();
        CancellationToken token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedAsync(context, token);
        Guid[] seededIds =
        [
            ConsumableCatalogueSeed.HealthPotionId,
            ConsumableCatalogueSeed.ManaPotionId,
            ConsumableCatalogueSeed.RegenerationPotionId,
            ConsumableCatalogueSeed.StrengthVialId,
            ConsumableCatalogueSeed.ProtectionVialId,
            CombatInventorySeed.WeaponItemId,
            CombatInventorySeed.PotionItemId,
        ];
        List<Item> seeded = await context
            .Items.Where(item => seededIds.Contains(item.Id))
            .ToListAsync(token);
        seeded.Should().HaveCount(seededIds.Length);
        seeded.ForEach(item => item.Description = "");
        Item written = seeded.Single(item => item.Id == CombatInventorySeed.WeaponItemId);
        written.Description = "Written by a designer.";
        List<Guid> lootIds = await context
            .LootTableEntries.Select(entry => entry.ItemId)
            .Distinct()
            .ToListAsync(token);
        List<Item> loot = await context
            .Items.Include(item => item.Category)
            .Include(item => item.Rarity)
            .Where(item => lootIds.Contains(item.Id))
            .ToListAsync(token);
        loot.ForEach(item => item.LevelRequired = 17);
        Item outsideLoot = await context
            .Items.Where(item => !lootIds.Contains(item.Id) && !seededIds.Contains(item.Id))
            .OrderBy(item => item.Name)
            .FirstAsync(token);
        outsideLoot.LevelRequired = 17;
        await context.SaveChangesAsync(token);

        // Act
        await DataSeeder.SeedAsync(context, token);

        // Assert
        Dictionary<Guid, string> descriptions = await context
            .Items.Where(item => seededIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Description, token);
        descriptions[ConsumableCatalogueSeed.HealthPotionId]
            .Should()
            .Be("A bitter red draught. Restores a quarter of your health.");
        descriptions.Values.Should().OnlyContain(description => description.Length > 0);
        descriptions[CombatInventorySeed.WeaponItemId].Should().Be("Written by a designer.");

        Dictionary<string, int> levelsByRarity = new()
        {
            ["Common"] = 1,
            ["Uncommon"] = 2,
            ["Rare"] = 4,
            ["Epic"] = 6,
            ["Legendary"] = 8,
        };
        loot.Should()
            .Contain(item => item.Category.Label != "POTION" && item.Category.Label != "VIAL");
        outsideLoot.LevelRequired.Should().Be(17, "it is in no loot table");
        foreach (Item item in loot)
        {
            int expected = item.Category.Label is "POTION" or "VIAL"
                ? 1
                : levelsByRarity[item.Rarity.Label];
            item.LevelRequired.Should().Be(expected, item.Name);
        }
    }

    [Theory]
    [InlineData(
        "WEAPON",
        "Rare weapon. Held in the right hand, it leaves the left free for a shield."
    )]
    [InlineData(
        "SWORD",
        "Rare sword. Held in the right hand, it leaves the left free for a shield."
    )]
    [InlineData(
        "TWO_HANDED_SWORD",
        "Rare two-handed sword. It takes both hands, so no shield beside it."
    )]
    [InlineData("SHIELD", "Rare shield. Held in the left hand, beside a one-handed weapon.")]
    [InlineData("ARMOR", "Rare armor. Worn on the body.")]
    [InlineData(
        "RING",
        "Rare ring. It takes one of your two jewelry slots, so two can be worn at once."
    )]
    [InlineData(
        "AMULET",
        "Rare amulet. It takes one of your two jewelry slots, beside a ring or another amulet."
    )]
    [InlineData("POTION", "Rare potion. It goes in your potion bag, apart from your gear.")]
    [InlineData("VIAL", "Rare vial. Unlike a potion, it takes a slot in your main bag.")]
    [InlineData("BOOTS", "")]
    public void DescribeItem_Category_TellsWhatTheItemIsFor(string category, string expected)
    {
        // Act
        string description = RewardFakeDataGenerator.DescribeItem(category, "Rare");

        // Assert
        description.Should().Be(expected);
    }

    [Fact]
    public async Task SeedAsync_AuthoredDescriptionsAreRestoredAndUnmanagedOnesAreKept()
    {
        // Arrange a database seeded when generated items still had a Bogus stock text.
        await using RewardDbContext context = CreateInMemoryDbContext();
        CancellationToken token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedAsync(context, token);
        List<Item> items = await context
            .Items.Include(item => item.Category)
            .Include(item => item.Rarity)
            .ToListAsync(token);
        Dictionary<Guid, string> handWritten = items
            .Where(item =>
                item.Id == ConsumableCatalogueSeed.HealthPotionId
                || item.Id == ConsumableCatalogueSeed.ManaPotionId
                || item.Id == ConsumableCatalogueSeed.RegenerationPotionId
                || item.Id == ConsumableCatalogueSeed.StrengthVialId
                || item.Id == ConsumableCatalogueSeed.ProtectionVialId
                || item.Id == ConsumableCatalogueSeed.LifeFlaskId
                || item.Id == ConsumableCatalogueSeed.MoonlightFlaskId
                || item.Id == CombatInventorySeed.WeaponItemId
                || item.Id == CombatInventorySeed.PotionItemId
            )
            .ToDictionary(item => item.Id, item => item.Description);
        handWritten.Should().HaveCount(9);
        List<Item> generated = items.Where(item => !handWritten.ContainsKey(item.Id)).ToList();
        generated.Should().HaveCount(EquipmentCatalogue.Items.Count);
        generated.Should().OnlyContain(item => item.Description.Length > 0);
        // The text Bogus wrote for these items before.
        var faker = new Bogus.Faker("en") { Random = new Bogus.Randomizer(7) };
        generated.ForEach(item => item.Description = faker.Commerce.ProductDescription());
        await context.SaveChangesAsync(token);

        // Act
        await DataSeeder.SeedAsync(context, token);

        // Assert
        foreach (Item item in generated)
        {
            item.Description.Should()
                .Be(EquipmentCatalogue.Items.Single(x => x.Code == item.CatalogueCode).Description);
        }

        items
            .Where(item => handWritten.ContainsKey(item.Id))
            .Should()
            .OnlyContain(item => item.Description == handWritten[item.Id]);
    }

    [Fact]
    public async Task SeedAsync_EmptyDatabase_PutsNoConsumableWithoutEffectInAnyLootTable()
    {
        // Arrange
        await using RewardDbContext context = CreateInMemoryDbContext();
        CancellationToken token = TestContext.Current.CancellationToken;

        // Act
        await DataSeeder.SeedAsync(context, token);

        // Assert
        List<LootTable> tables = await LoadLootTablesAsync(context, token);
        tables.Should().HaveCount(10);
        AssertOnlyUsefulLoot(tables);
    }

    [Fact]
    public async Task SeedAsync_ExistingDatabase_RemovesLootWithoutEffectButKeepsTheItems()
    {
        // Arrange a database seeded when generated potions could drop, one of them alone in its
        // rarity rule.
        await using RewardDbContext context = CreateInMemoryDbContext();
        CancellationToken token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedAsync(context, token);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var mythic = new Rarity
        {
            Id = Guid.NewGuid(),
            Label = "Mythic",
            Color = "#FF0000",
            Rank = 6,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var uselessPotion = new Item
        {
            Id = Guid.NewGuid(),
            Category = await context.Categories.SingleAsync(x => x.Label == "POTION", token),
            Rarity = mythic,
            Name = "Useless potion",
            Stackable = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        LootTable chest = await context
            .LootTables.Include(table => table.RarityRules)
            .FirstAsync(table => table.SourceType == "CHEST", token);
        var rule = new LootRarityRule
        {
            Id = Guid.NewGuid(),
            LootTable = chest,
            Rarity = mythic,
            Weight = 1,
        };
        rule.Entries.Add(
            new LootTableEntry
            {
                Id = Guid.NewGuid(),
                LootRarityRule = rule,
                Item = uselessPotion,
                Weight = 1,
                MinQuantity = 1,
                MaxQuantity = 1,
            }
        );
        context.LootRarityRules.Add(rule);
        await context.SaveChangesAsync(token);

        // Act
        await DataSeeder.SeedAsync(context, token);

        // Assert
        (await context.Items.AnyAsync(item => item.Id == uselessPotion.Id, token))
            .Should()
            .BeTrue();
        (await context.LootRarityRules.AnyAsync(x => x.Id == rule.Id, token)).Should().BeFalse();
        AssertOnlyUsefulLoot(await LoadLootTablesAsync(context, token));
    }

    private static Task<List<LootTable>> LoadLootTablesAsync(
        RewardDbContext context,
        CancellationToken token
    ) =>
        context
            .LootTables.Include(table => table.RarityRules)
                .ThenInclude(rule => rule.Entries)
                    .ThenInclude(entry => entry.Item)
                        .ThenInclude(item => item.Category)
            .Include(table => table.RarityRules)
                .ThenInclude(rule => rule.Entries)
                    .ThenInclude(entry => entry.Item)
                        .ThenInclude(item => item.Effects)
            .ToListAsync(token);

    /// <summary>No useless consumable, the five real ones everywhere, and every table draws.</summary>
    private static void AssertOnlyUsefulLoot(IReadOnlyList<LootTable> tables)
    {
        Guid[] realConsumables =
        [
            ConsumableCatalogueSeed.HealthPotionId,
            ConsumableCatalogueSeed.ManaPotionId,
            ConsumableCatalogueSeed.RegenerationPotionId,
            ConsumableCatalogueSeed.StrengthVialId,
            ConsumableCatalogueSeed.ProtectionVialId,
        ];
        var selection = new LootSelectionService(new SystemRandomNumberGenerator());
        foreach (LootTable table in tables)
        {
            List<LootTableEntry> entries = table.RarityRules.SelectMany(x => x.Entries).ToList();
            entries
                .Should()
                .NotContain(entry =>
                    (entry.Item.Category.Label == "POTION" || entry.Item.Category.Label == "VIAL")
                    && entry.Item.Effects.Count == 0
                );
            entries.Select(entry => entry.ItemId).Should().Contain(realConsumables);
            selection.Select(table).Should().NotBeEmpty();
        }
    }

    private static RewardDbContext CreateInMemoryDbContext() =>
        new(
            new DbContextOptionsBuilder<RewardDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options
        );
}
