using Bogus;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Infrastructure.Persistence.Seeding;

public static class RewardFakeDataGenerator
{
    private static readonly ItemCategory[] Categories =
    [
        ItemCategory.Weapon,
        ItemCategory.Armor,
        ItemCategory.Shield,
        ItemCategory.Ring,
        ItemCategory.Amulet,
        ItemCategory.Potion,
        ItemCategory.Vial,
    ];

    public static IReadOnlyList<Category> CreateCategories(DateTimeOffset now) =>
        Categories
            .Select(category => new Category
            {
                Id = Guid.NewGuid(),
                Label = category.ToCode(),
                CreatedAt = now,
                UpdatedAt = now,
            })
            .ToList();

    public static IReadOnlyList<Rarity> CreateRarities(DateTimeOffset now) =>
        [
            CreateRarity(ItemRarity.Common, "#9CA3AF", 1, now),
            CreateRarity(ItemRarity.Uncommon, "#22C55E", 2, now),
            CreateRarity(ItemRarity.Rare, "#3B82F6", 3, now),
            CreateRarity(ItemRarity.Epic, "#A855F7", 4, now),
            CreateRarity(ItemRarity.Legendary, "#F59E0B", 5, now),
        ];

    public static IReadOnlyList<RewardSource> CreateRewardSources() =>
        [
            CreateRewardSource(RewardSourceType.Monster, "Standard monster defeated in combat."),
            CreateRewardSource(RewardSourceType.Boss, "Boss defeated in combat."),
            CreateRewardSource(RewardSourceType.Chest, "Chest opened in a dungeon."),
        ];

    public static IReadOnlyList<EquipmentSlot> CreateEquipmentSlots(DateTimeOffset now) =>
        new[]
        {
            EquipmentSlotName.RightHand,
            EquipmentSlotName.LeftHand,
            EquipmentSlotName.Body,
            EquipmentSlotName.Jewelry1,
            EquipmentSlotName.Jewelry2,
        }
            .Select(name => new EquipmentSlot
            {
                Id = Guid.NewGuid(),
                Name = name.ToCode(),
                CreatedAt = now,
                UpdatedAt = now,
            })
            .ToList();

    /// <summary>Migration fingerprint only. Never use these fake products for new content.</summary>
    public static IReadOnlyList<Item> GenerateLegacyItems(
        IReadOnlyList<Category> categories,
        IReadOnlyList<Rarity> rarities,
        DateTimeOffset now,
        int count = 40
    )
    {
        List<Item> items = new Faker<Item>("en")
            .UseSeed(379)
            .RuleFor(item => item.Id, _ => Guid.NewGuid())
            .RuleFor(
                item => item.CategoryId,
                faker => categories[faker.Random.Int(0, categories.Count - 1)].Id
            )
            .RuleFor(
                item => item.RarityId,
                faker => rarities[faker.Random.Int(0, rarities.Count - 1)].Id
            )
            .RuleFor(
                item => item.Name,
                faker =>
                    $"{faker.Commerce.Color()} {faker.Commerce.ProductMaterial()} {faker.Commerce.ProductName()}"
            )
            // Kept only so the seeded random sequence, and so every generated name, stays the
            // same; the description is replaced below.
            .RuleFor(item => item.Description, faker => faker.Commerce.ProductDescription())
            .RuleFor(item => item.LevelRequired, faker => faker.Random.Int(1, 20))
            .RuleFor(
                item => item.Stackable,
                (_, item) =>
                    Enum.TryParse(
                        categories.Single(category => category.Id == item.CategoryId).Label,
                        ignoreCase: true,
                        out ItemCategory category
                    ) && category.IsConsumable()
            )
            .RuleFor(
                item => item.BaseDamage,
                (_, item) =>
                    categories.Single(category => category.Id == item.CategoryId).Label
                    == ItemCategory.Weapon.ToCode()
                        ? item.LevelRequired + 5
                        : 0
            )
            .RuleFor(item => item.CreatedAt, _ => now)
            .RuleFor(item => item.UpdatedAt, _ => now)
            .Generate(count);
        foreach (Item item in items)
        {
            item.Description = DescribeItem(
                categories.Single(category => category.Id == item.CategoryId).Label,
                rarities.Single(rarity => rarity.Id == item.RarityId).Label
            );
        }

        return items;
    }

    /// <summary>
    /// The stock texts Bogus wrote as descriptions of the generated items before they had a
    /// useful one. Nobody writes these by hand, so only generated rows carry them.
    /// </summary>
    public static IReadOnlyList<string> StockDescriptions { get; } =
        ((Bogus.Bson.BArray)Database.Get("commerce", "product_description", "en", "en"))
            .Cast<Bogus.Bson.BValue>()
            .Select(value => value.StringValue)
            .ToList();

    /// <summary>
    /// What a generated item is for, from its rarity and the slot rules of its category
    /// (<see cref="ItemCategoryEquipmentExtensions"/>). Stats and level are on the sheet already.
    /// Empty for an unknown category.
    /// </summary>
    public static string DescribeItem(string categoryLabel, string rarityLabel) =>
        categoryLabel.TryToItemCategory() switch
        {
            ItemCategory.Weapon =>
                $"{rarityLabel} weapon. Held in the right hand, it leaves the left free for a shield.",
            ItemCategory.Sword =>
                $"{rarityLabel} sword. Held in the right hand, it leaves the left free for a shield.",
            ItemCategory.TwoHandedSword =>
                $"{rarityLabel} two-handed sword. It takes both hands, so no shield beside it.",
            ItemCategory.Shield =>
                $"{rarityLabel} shield. Held in the left hand, beside a one-handed weapon.",
            ItemCategory.Armor => $"{rarityLabel} armor. Worn on the body.",
            ItemCategory.Ring =>
                $"{rarityLabel} ring. It takes one of your two jewelry slots, so two can be worn at once.",
            ItemCategory.Amulet =>
                $"{rarityLabel} amulet. It takes one of your two jewelry slots, beside a ring or another amulet.",
            ItemCategory.Potion =>
                $"{rarityLabel} potion. It goes in your potion bag, apart from your gear.",
            ItemCategory.Vial =>
                $"{rarityLabel} vial. Unlike a potion, it takes a slot in your main bag.",
            _ => string.Empty,
        };

    public static IReadOnlyList<Inventory> CreateTestInventories(DateTimeOffset now) =>
        [
            CreateInventory("11111111-1111-1111-1111-111111111111", now),
            CreateInventory("22222222-2222-2222-2222-222222222222", now),
            CreateInventory("33333333-3333-3333-3333-333333333333", now),
        ];

    /// <summary>Creates NORMAL and HARD CHEST contexts for the four dungeon floors.</summary>
    public static IReadOnlyList<LootTable> CreateChestLootTables(
        IReadOnlyList<Item> items,
        DateTimeOffset now
    )
    {
        // Give harder and later contexts more draws while retaining the database default of one.
        (int Floor, ChestLootDifficulty Difficulty, int DrawCount)[] contexts =
        [
            (1, ChestLootDifficulty.Normal, 2),
            (1, ChestLootDifficulty.Hard, 3),
            (2, ChestLootDifficulty.Normal, 3),
            (2, ChestLootDifficulty.Hard, 4),
            (3, ChestLootDifficulty.Normal, 4),
            (3, ChestLootDifficulty.Hard, 5),
            (4, ChestLootDifficulty.Normal, 5),
            (4, ChestLootDifficulty.Hard, 6),
        ];

        // Build one complete weighted graph for each exact dungeon context.
        return contexts
            .Select(context =>
            {
                string difficulty = context.Difficulty.ToCode();
                var table = new LootTable
                {
                    Id = Guid.NewGuid(),
                    Name = $"Chest floor {context.Floor} {difficulty}",
                    Floor = context.Floor,
                    Difficulty = difficulty,
                    SourceType = "CHEST",
                    DrawCount = context.DrawCount,
                    CreatedAt = now,
                    UpdatedAt = now,
                };

                // Give every catalogue rarity a rule backed by up to five concrete items.
                foreach (IGrouping<Guid, Item> rarityItems in items.GroupBy(item => item.RarityId))
                {
                    Item firstItem = rarityItems.First();
                    var rule = new LootRarityRule
                    {
                        Id = Guid.NewGuid(),
                        LootTableId = table.Id,
                        LootTable = table,
                        RarityId = rarityItems.Key,
                        Rarity = firstItem.Rarity,
                        Weight = Math.Max(1, 100 / Math.Max(firstItem.Rarity.Rank, 1)),
                    };

                    // Keep equipment singular while allowing stackable consumables to vary inclusively.
                    foreach (Item item in rarityItems.Take(5))
                    {
                        rule.Entries.Add(
                            new LootTableEntry
                            {
                                Id = Guid.NewGuid(),
                                LootRarityRuleId = rule.Id,
                                LootRarityRule = rule,
                                ItemId = item.Id,
                                Item = item,
                                Weight = 1,
                                MinQuantity = 1,
                                MaxQuantity = item.Stackable ? 3 : 1,
                            }
                        );
                    }

                    table.RarityRules.Add(rule);
                }

                return table;
            })
            .ToList();
    }

    /// <summary>Creates a mix of active and inactive marketplace listings so filtering is testable.</summary>
    public static IReadOnlyList<MarketplaceListing> CreateMarketplaceListings(
        IReadOnlyList<Inventory> inventories,
        IReadOnlyList<ItemInstance> availableInstances,
        DateTimeOffset now
    )
    {
        var faker = new Faker("en") { Random = new Randomizer(381) };
        string[] statuses =
        [
            MarketplaceListingStatus.Active,
            MarketplaceListingStatus.Active,
            MarketplaceListingStatus.Active,
            MarketplaceListingStatus.Sold,
            MarketplaceListingStatus.Cancelled,
            MarketplaceListingStatus.Expired,
        ];
        var listings = new List<MarketplaceListing>();

        foreach (Inventory inventory in inventories)
        {
            IEnumerable<ItemInstance> candidates = availableInstances
                .Where(instance => instance.InventoryId == inventory.Id)
                .Take(statuses.Length);

            foreach (
                (ItemInstance itemInstance, string status) in candidates.Zip(
                    faker.Random.Shuffle(statuses)
                )
            )
            {
                listings.Add(
                    new MarketplaceListing
                    {
                        Id = Guid.NewGuid(),
                        ItemInstanceId = itemInstance.Id,
                        SellerId = inventory.HeroId,
                        Quantity = itemInstance.Quantity,
                        Price = faker.Random.Decimal(5, 500),
                        Status = status,
                        CreatedAt = now,
                        UpdatedAt = now,
                    }
                );
            }
        }

        return listings;
    }

    private static Rarity CreateRarity(
        ItemRarity rarity,
        string color,
        int rank,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Label = rarity.ToString(),
            Color = color,
            Rank = rank,
            CreatedAt = now,
            UpdatedAt = now,
        };

    private static Inventory CreateInventory(string heroId, DateTimeOffset now) =>
        new()
        {
            Id = Guid.NewGuid(),
            HeroId = Guid.Parse(heroId),
            ItemCapacity = 40,
            PotionCapacity = 20,
            CreatedAt = now,
            UpdatedAt = now,
        };

    private static RewardSource CreateRewardSource(RewardSourceType type, string description) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = type.ToCode(),
            Description = description,
        };
}
