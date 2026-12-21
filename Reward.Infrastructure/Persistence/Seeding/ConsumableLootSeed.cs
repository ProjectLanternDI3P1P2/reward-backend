using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Infrastructure.Persistence.Seeding;

public static class ConsumableLootSeed
{
    public static readonly Guid MonsterLootTableId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000031"
    );
    public static readonly Guid BossLootTableId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000032"
    );
    private static readonly Guid FallbackBossSwordId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000033"
    );
    private const string FallbackBossSwordDescription =
        "A heavy blade a boss guards with its life. It hits hard.";

    internal static async Task SeedAsync(
        RewardDbContext context,
        IReadOnlyList<Item> consumables,
        CancellationToken cancellationToken
    )
    {
        string monster = RewardSourceType.Monster.ToCode();
        string boss = RewardSourceType.Boss.ToCode();
        string chest = RewardSourceType.Chest.ToCode();
        List<LootTable> tables = await context
            .LootTables.Where(table =>
                table.SourceType == chest || table.SourceType == monster || table.SourceType == boss
            )
            .Include(table => table.RarityRules)
                .ThenInclude(rule => rule.Entries)
            .ToListAsync(cancellationToken);

        if (!tables.Any(table => table.Id == MonsterLootTableId))
        {
            var table = CreateTable(MonsterLootTableId, "Monster loot", monster, 1);
            tables.Add(table);
            context.LootTables.Add(table);
        }

        if (!tables.Any(table => table.Id == BossLootTableId))
        {
            var table = CreateTable(BossLootTableId, "Boss loot", boss, 2);
            tables.Add(table);
            context.LootTables.Add(table);
            Item equipment = await FindBossEquipmentAsync(context, cancellationToken);
            AddEntry(context, table, equipment, 3);
        }

        foreach (LootTable table in tables)
        {
            HashSet<Guid> existingItems = table
                .RarityRules.SelectMany(rule => rule.Entries)
                .Select(entry => entry.ItemId)
                .ToHashSet();
            // A weight of 0 never drops: the flasks come back at each entry, they are not loot.
            foreach (
                Item item in consumables.Where(item =>
                    !existingItems.Contains(item.Id)
                    && ConsumableCatalogueSeed.LootWeights[item.Id] > 0
                )
            )
            {
                AddEntry(context, table, item, ConsumableCatalogueSeed.LootWeights[item.Id]);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await DataSeeder.FillEmptyDescriptionsAsync(
            context,
            new Dictionary<Guid, string> { [FallbackBossSwordId] = FallbackBossSwordDescription },
            cancellationToken
        );
    }

    private static void AddEntry(RewardDbContext context, LootTable table, Item item, int weight)
    {
        LootRarityRule? rule = table.RarityRules.FirstOrDefault(rule =>
            rule.RarityId == item.RarityId
        );
        if (rule is null)
        {
            rule = new LootRarityRule
            {
                Id = Guid.NewGuid(),
                LootTable = table,
                RarityId = item.RarityId,
                Weight = Math.Max(1, 100 / Math.Max(item.Rarity.Rank, 1)),
            };
            context.Add(rule);
        }

        context.Add(
            new LootTableEntry
            {
                Id = Guid.NewGuid(),
                LootRarityRule = rule,
                ItemId = item.Id,
                Weight = weight,
                MinQuantity = 1,
                MaxQuantity = 1,
            }
        );
    }

    private static LootTable CreateTable(Guid id, string name, string sourceType, int drawCount)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new LootTable
        {
            Id = id,
            Name = name,
            SourceType = sourceType,
            Difficulty = ChestLootDifficulty.Normal.ToCode(),
            DrawCount = drawCount,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private static async Task<Item> FindBossEquipmentAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        string[] equipmentCategories = Enum.GetValues<ItemCategory>()
            .Where(category => !category.IsConsumable())
            .Select(category => category.ToCode())
            .ToArray();
        int rareRank = ItemRarity.Rare.ToRank();
        Item? equipment = await context
            .Items.Include(item => item.Rarity)
            .Where(item =>
                item.Rarity.Rank >= rareRank
                && equipmentCategories.Contains(item.Category.Label.ToUpper())
            )
            .OrderBy(item => item.Rarity.Rank)
            .ThenBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (equipment is not null)
        {
            return equipment;
        }

        // Development databases with a small custom catalogue still need the boss guarantee.
        string weaponCode = ItemCategory.Weapon.ToCode();
        string rareLabel = ItemRarity.Rare.ToString();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var fallback = new Item
        {
            Id = FallbackBossSwordId,
            Category = await context.Categories.SingleAsync(
                x => x.Label == weaponCode,
                cancellationToken
            ),
            Rarity = await context.Rarities.SingleAsync(
                x => x.Label == rareLabel,
                cancellationToken
            ),
            Name = "Boss training sword",
            Description = FallbackBossSwordDescription,
            LevelRequired = 1,
            BaseDamage = 20,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.Items.Add(fallback);
        return fallback;
    }
}
