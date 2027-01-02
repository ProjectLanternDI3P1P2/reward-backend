using Bogus;
using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Services;

namespace Reward.Infrastructure.Persistence.Seeding;

public static class DataSeeder
{
    /// <summary>
    /// Seeds reproducible development data: the game catalogue, then browsable test inventories.
    /// Each data family is independently idempotent so existing development databases evolve.
    /// </summary>
    public static async Task SeedAsync(
        RewardDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        await SeedCatalogueAsync(context, cancellationToken);

        // Preserve existing inventory seed data while allowing later seed families to be added.
        if (!await context.Inventories.AnyAsync(cancellationToken))
        {
            await SeedInventoryDataAsync(context, cancellationToken);
        }

        // Seed marketplace listings independently so older development databases receive browsable listings.
        await SeedMarketplaceDataAsync(context, cancellationToken);
        await CombatInventorySeed.SeedAsync(context, cancellationToken);
    }

    /// <summary>
    /// Seeds what the game needs in every environment: slots, items with their stats, and the
    /// loot tables. Without them every chest opening fails. Holds no player data, and only adds
    /// what is missing.
    /// </summary>
    public static async Task SeedCatalogueAsync(
        RewardDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        // Seed reward sources independently so older development databases receive the catalogue.
        List<string> existingSources = await context
            .RewardSources.Select(source => source.Name)
            .ToListAsync(cancellationToken);
        context.RewardSources.AddRange(
            RewardFakeDataGenerator
                .CreateRewardSources()
                .Where(source => !existingSources.Contains(source.Name))
        );
        await context.SaveChangesAsync(cancellationToken);

        await SeedItemsAsync(context, cancellationToken);

        IReadOnlyList<Item> consumables = await ConsumableCatalogueSeed.SeedAsync(
            context,
            cancellationToken
        );
        await EquipmentCatalogueSeed.SeedAsync(context, cancellationToken);

        // Generated items seeded with a Bogus stock text get their useful description.
        await SeedGeneratedDescriptionsAsync(context, cancellationToken);

        // Give every equippable item its stats, also in databases seeded before items had any.
        await SeedItemStatsAsync(context, cancellationToken);

        // Seed chest contexts independently because older development databases already have inventories.
        await SeedChestLootDataAsync(context, cancellationToken);

        await ConsumableLootSeed.SeedAsync(context, consumables, cancellationToken);
        await EquipmentCatalogueLootSeed.SeedAsync(context, cancellationToken);

        // Also in databases seeded before: a consumable without effect must not drop.
        await RemoveLootWithoutEffectAsync(context, cancellationToken);

        // After every loot table, also in databases seeded before loot required a level.
        await SeedLootLevelsAsync(context, cancellationToken);
    }

    /// <summary>
    /// Replaces the stock texts of generated items, and only them: a description written by
    /// hand never equals a Bogus stock text, so it is never overwritten.
    /// </summary>
    private static async Task SeedGeneratedDescriptionsAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<string> stockDescriptions = RewardFakeDataGenerator.StockDescriptions;
        List<Item> items = await context
            .Items.Include(item => item.Category)
            .Include(item => item.Rarity)
            .Where(item => stockDescriptions.Contains(item.Description))
            .ToListAsync(cancellationToken);
        foreach (Item item in items)
        {
            item.Description = RewardFakeDataGenerator.DescribeItem(
                item.Category.Label,
                item.Rarity.Label
            );
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Takes out of every loot table the consumables that have no effect: drinking them does
    /// nothing. The items stay, they may sit in inventories. A rarity rule left without entries
    /// is removed too, because the draw refuses a table with an empty rule.
    /// </summary>
    private static async Task RemoveLootWithoutEffectAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        string[] consumableCategories = ConsumableCategories();
        context.LootTableEntries.RemoveRange(
            await context
                .LootTableEntries.Where(entry =>
                    consumableCategories.Contains(entry.Item.Category.Label.ToUpper())
                    && !entry.Item.Effects.Any()
                )
                .ToListAsync(cancellationToken)
        );
        await context.SaveChangesAsync(cancellationToken);

        context.LootRarityRules.RemoveRange(
            await context
                .LootRarityRules.Where(rule => !rule.Entries.Any())
                .ToListAsync(cancellationToken)
        );
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string[] ConsumableCategories() =>
        Enum.GetValues<ItemCategory>()
            .Where(category => category.IsConsumable())
            .Select(category => category.ToCode())
            .ToArray();

    /// <summary>
    /// Items a loot table can drop require a level by rarity, consumables level 1: their level is
    /// reset from the rarity at every start, so a level set by hand on them does not last. Items
    /// outside every loot table, such as the rest of the generated catalogue that only fills the
    /// development inventories, keep their level.
    /// </summary>
    private static async Task SeedLootLevelsAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        List<Item> items = await context
            .Items.Include(item => item.Category)
            .Include(item => item.Rarity)
            .Where(item => context.LootTableEntries.Any(entry => entry.ItemId == item.Id))
            .ToListAsync(cancellationToken);
        foreach (Item item in items)
        {
            if (
                item.CatalogueCode is not null
                && !EquipmentCatalogue.Items.Any(x => x.Id == item.Id)
            )
                continue;
            if (item.Category.Label.TryToItemCategory()?.IsConsumable() == true)
            {
                item.LevelRequired = 1;
            }
            else if (Enum.TryParse(item.Rarity.Label, ignoreCase: true, out ItemRarity rarity))
            {
                item.LevelRequired = rarity.ToLevelRequired();
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Gives seeded items created before they had a description their sentence. A description
    /// already written is kept.
    /// </summary>
    internal static async Task FillEmptyDescriptionsAsync(
        RewardDbContext context,
        IReadOnlyDictionary<Guid, string> descriptions,
        CancellationToken cancellationToken
    )
    {
        Guid[] ids = descriptions.Keys.ToArray();
        List<Item> items = await context
            .Items.Where(item => ids.Contains(item.Id) && item.Description == "")
            .ToListAsync(cancellationToken);
        foreach (Item item in items)
        {
            item.Description = descriptions[item.Id];
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedItemsAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        // Create the missing catalogue dimensions before items reference them.
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<Category> categories = await context.Categories.ToListAsync(cancellationToken);
        foreach (
            Category category in RewardFakeDataGenerator
                .CreateCategories(now)
                .Where(candidate => categories.All(existing => existing.Label != candidate.Label))
                .ToList()
        )
        {
            categories.Add(category);
            context.Categories.Add(category);
        }

        // The legacy generator's seven categories stay frozen for migration fingerprints.
        // New authored families add their dimensions without changing old item identities.
        foreach (var category in EquipmentCatalogue.Items.Select(x => x.Category).Distinct())
        {
            if (categories.Any(existing => existing.Label == category.ToCode()))
                continue;
            var dimension = new Category
            {
                Id = Guid.NewGuid(),
                Label = category.ToCode(),
                CreatedAt = now,
                UpdatedAt = now,
            };
            categories.Add(dimension);
            context.Categories.Add(dimension);
        }

        List<Rarity> rarities = await context.Rarities.ToListAsync(cancellationToken);
        foreach (
            Rarity rarity in RewardFakeDataGenerator
                .CreateRarities(now)
                .Where(candidate => rarities.All(existing => existing.Label != candidate.Label))
                .ToList()
        )
        {
            rarities.Add(rarity);
            context.Rarities.Add(rarity);
        }

        List<string> slotNames = await context
            .EquipmentSlots.Select(slot => slot.Name)
            .ToListAsync(cancellationToken);
        context.EquipmentSlots.AddRange(
            RewardFakeDataGenerator
                .CreateEquipmentSlots(now)
                .Where(slot => !slotNames.Contains(slot.Name))
        );
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Every item except the consumables, which have their own seed.</summary>
    private static IQueryable<Item> CatalogueItems(RewardDbContext context)
    {
        Guid[] consumableIds = ConsumableCatalogueSeed.LootWeights.Keys.ToArray();
        return context.Items.Where(item => !consumableIds.Contains(item.Id));
    }

    private static async Task SeedInventoryDataAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<Category> categories = await context.Categories.ToListAsync(cancellationToken);
        List<EquipmentSlot> slots = await context.EquipmentSlots.ToListAsync(cancellationToken);
        // Item ids are random: order by name so the seeded shuffle stays reproducible.
        List<Item> items = await CatalogueItems(context)
            .Where(item =>
                item.CatalogueCode == null
                || (
                    !item.CatalogueCode.StartsWith("boss-")
                    && !item.CatalogueCode.StartsWith("legacy-consumable-")
                )
            )
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);

        // Create browsable test inventories before their item instances.
        IReadOnlyList<Inventory> inventories = RewardFakeDataGenerator.CreateTestInventories(now);
        await context.Inventories.AddRangeAsync(inventories, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        // Populate owned item stacks after both catalogue and inventory rows are durable.
        List<ItemInstance> instances = CreateItemInstances(inventories, items, categories, now);
        await context.ItemInstances.AddRangeAsync(instances, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        // Add a small equipped subset for the existing inventory read use cases.
        List<Equipment> equipment = CreateEquipment(inventories, instances, slots, now);
        await context.Equipment.AddRangeAsync(equipment, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Adds the <see cref="ItemStatRules"/> bonuses to every item that has no modifier yet.
    /// Modifiers are shared rows ("ATTACK +4"), reused across items.
    /// </summary>
    internal static async Task SeedItemStatsAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        List<Item> items = await context
            .Items.Include(item => item.Category)
            .Include(item => item.Rarity)
            .Where(item => !item.Modifiers.Any())
            .ToListAsync(cancellationToken);
        if (items.Count == 0)
            return;

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Dictionary<string, Modifier> modifiers = await context.Modifiers.ToDictionaryAsync(
            modifier => modifier.Name,
            cancellationToken
        );
        foreach (Item item in items)
        {
            if (!TryGetCategory(item.Category.Label, out ItemCategory category))
                continue;
            foreach (ItemStat stat in ItemStatRules.For(category, item.Rarity.Rank))
            {
                string name = ModifierName(stat);
                if (!modifiers.TryGetValue(name, out Modifier? modifier))
                {
                    modifier = new Modifier
                    {
                        Id = Guid.NewGuid(),
                        Name = name,
                        Stat = stat.Stat,
                        Value = stat.Value,
                        Type = ItemStatRules.FlatType,
                        CreatedAt = now,
                        UpdatedAt = now,
                    };
                    modifiers.Add(name, modifier);
                    context.Modifiers.Add(modifier);
                }

                item.Modifiers.Add(
                    new ItemModifier
                    {
                        ItemId = item.Id,
                        ModifierId = modifier.Id,
                        Item = item,
                        Modifier = modifier,
                    }
                );
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static string ModifierName(ItemStat stat) =>
        $"{stat.Stat} {(stat.Value >= 0 ? "+" : "")}{stat.Value:0.##}";

    private static bool TryGetCategory(string label, out ItemCategory category)
    {
        try
        {
            category = label.ToItemCategory();
            return true;
        }
        catch (InvalidOperationException)
        {
            category = default;
            return false;
        }
    }

    private static async Task SeedChestLootDataAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        // Reuse the seeded catalogue so generated loot is immediately meaningful to developers.
        // Generated consumables have no effect: drinking them would do nothing, so they never drop.
        string[] consumableCategories = ConsumableCategories();
        List<Item> items = await CatalogueItems(context)
            .Where(item => item.CatalogueCode == null || !item.CatalogueCode.StartsWith("boss-"))
            .Where(item =>
                !consumableCategories.Contains(item.Category.Label.ToUpper()) || item.Effects.Any()
            )
            .Include(item => item.Rarity)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            throw new InvalidOperationException(
                "Chest loot tables require at least one catalogue item."
            );
        }

        // Read existing strict contexts so repeated starts only add missing combinations.
        var existingContexts = await context
            .LootTables.Where(table => table.SourceType == "CHEST" && table.Floor != null)
            .Select(table => new { table.Floor, table.Difficulty })
            .ToListAsync(cancellationToken);

        // Add exactly the missing floor/difficulty tables and their weighted children.
        IReadOnlyList<LootTable> candidateTables = RewardFakeDataGenerator.CreateChestLootTables(
            items,
            DateTimeOffset.UtcNow
        );
        foreach (
            LootTable table in candidateTables.Where(candidate =>
                !existingContexts.Any(existing =>
                    existing.Floor == candidate.Floor && existing.Difficulty == candidate.Difficulty
                )
            )
        )
        {
            context.LootTables.Add(table);
        }

        // Commit all missing loot table graphs together.
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedMarketplaceDataAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        // Preserve existing marketplace seed data while allowing reproducible development runs.
        if (await context.MarketplaceListings.AnyAsync(cancellationToken))
        {
            return;
        }

        List<Inventory> inventories = await context
            .Inventories.OrderBy(inventory => inventory.Id)
            .ToListAsync(cancellationToken);

        // Only unowned stacks can be listed, matching the active marketplace invariant.
        List<ItemInstance> availableInstances = await context
            .ItemInstances.Where(instance => instance.Status == ItemInstanceStatus.Available)
            .OrderBy(instance => instance.Id)
            .ToListAsync(cancellationToken);

        if (inventories.Count == 0 || availableInstances.Count == 0)
        {
            return;
        }

        IReadOnlyList<MarketplaceListing> listings =
            RewardFakeDataGenerator.CreateMarketplaceListings(
                inventories,
                availableInstances,
                DateTimeOffset.UtcNow
            );

        await context.MarketplaceListings.AddRangeAsync(listings, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static List<ItemInstance> CreateItemInstances(
        IReadOnlyList<Inventory> inventories,
        IReadOnlyList<Item> items,
        IReadOnlyList<Category> categories,
        DateTimeOffset now
    )
    {
        var faker = new Faker("en") { Random = new Randomizer(380) };
        var instances = new List<ItemInstance>();

        foreach (Inventory inventory in inventories)
        {
            foreach (Item item in faker.Random.Shuffle(items).Take(14))
            {
                string categoryLabel = categories
                    .Single(value => value.Id == item.CategoryId)
                    .Label;
                bool consumable =
                    Enum.TryParse(categoryLabel, ignoreCase: true, out ItemCategory category)
                    && category.IsConsumable();
                instances.Add(
                    new ItemInstance
                    {
                        Id = Guid.NewGuid(),
                        ItemId = item.Id,
                        InventoryId = inventory.Id,
                        Status = faker.Random.Bool(0.15f)
                            ? ItemInstanceStatus.Reserved
                            : ItemInstanceStatus.Available,
                        Quantity = consumable ? faker.Random.Int(1, 10) : 1,
                        CreatedAt = now,
                        UpdatedAt = now,
                    }
                );
            }
        }

        return instances;
    }

    private static List<Equipment> CreateEquipment(
        IReadOnlyList<Inventory> inventories,
        IReadOnlyList<ItemInstance> instances,
        IReadOnlyList<EquipmentSlot> slots,
        DateTimeOffset now
    )
    {
        var equipment = new List<Equipment>();

        foreach (Inventory inventory in inventories)
        {
            IEnumerable<ItemInstance> available = instances
                .Where(instance =>
                    instance.InventoryId == inventory.Id
                    && instance.Status == ItemInstanceStatus.Available
                )
                .Take(2);

            foreach ((ItemInstance itemInstance, EquipmentSlot slot) in available.Zip(slots))
            {
                equipment.Add(
                    new Equipment
                    {
                        Id = Guid.NewGuid(),
                        HeroId = inventory.HeroId,
                        ItemInstanceId = itemInstance.Id,
                        SlotId = slot.Id,
                        Quantity = 1,
                        CreatedAt = now,
                        UpdatedAt = now,
                    }
                );
            }
        }

        return equipment;
    }
}
