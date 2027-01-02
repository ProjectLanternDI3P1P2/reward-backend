using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Infrastructure.Persistence.Seeding;

/// <summary>Updates the seeded loot pools while retaining custom entries and table identities.</summary>
public static class EquipmentCatalogueLootSeed
{
    public static async Task SeedAsync(RewardDbContext context, CancellationToken token)
    {
        var definitions = EquipmentCatalogue.Items.ToDictionary(x => x.Id);
        Guid[] ids = definitions.Keys.ToArray();
        var items = await context
            .Items.Include(x => x.Rarity)
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(token);
        var tables = await context
            .LootTables.Where(x =>
                x.Id == ConsumableLootSeed.BossLootTableId
                || (
                    x.SourceType == "CHEST"
                    && x.Floor >= 1
                    && x.Floor <= 4
                    && (x.Difficulty == "NORMAL" || x.Difficulty == "HARD")
                )
            )
            .Include(x => x.RarityRules)
                .ThenInclude(x => x.Entries)
                    .ThenInclude(x => x.Item)
            .ToListAsync(token);
        foreach (LootTable table in tables)
        {
            bool boss = table.Id == ConsumableLootSeed.BossLootTableId;
            var desired = items
                .Where(x =>
                    boss ? x.Rarity.Rank >= ItemRarity.Rare.ToRank() : !definitions[x.Id].BossOnly
                )
                .ToArray();
            var desiredIds = desired.Select(x => x.Id).ToHashSet();
            foreach (LootRarityRule rule in table.RarityRules)
            foreach (
                var entry in rule
                    .Entries.Where(x =>
                        x.Item.CatalogueCode != null && !desiredIds.Contains(x.ItemId)
                    )
                    .ToArray()
            )
            {
                context.LootTableEntries.Remove(entry);
                rule.Entries.Remove(entry);
            }

            foreach (Item item in desired)
            {
                if (table.RarityRules.SelectMany(x => x.Entries).Any(x => x.ItemId == item.Id))
                    continue;
                var rule = table.RarityRules.SingleOrDefault(x => x.RarityId == item.RarityId);
                if (rule is null)
                {
                    rule = new LootRarityRule
                    {
                        Id = Guid.NewGuid(),
                        LootTableId = table.Id,
                        LootTable = table,
                        RarityId = item.RarityId,
                        Rarity = item.Rarity,
                        Weight = Math.Max(1, 100 / item.Rarity.Rank),
                    };
                    context.LootRarityRules.Add(rule);
                }
                var entry = new LootTableEntry
                {
                    Id = Guid.NewGuid(),
                    LootRarityRuleId = rule.Id,
                    LootRarityRule = rule,
                    ItemId = item.Id,
                    Item = item,
                    Weight = boss ? 3 : 1,
                    MinQuantity = 1,
                    MaxQuantity = 1,
                };
                context.LootTableEntries.Add(entry);
            }
            foreach (var rule in table.RarityRules.Where(x => x.Entries.Count == 0).ToArray())
            {
                context.LootRarityRules.Remove(rule);
                table.RarityRules.Remove(rule);
            }
        }
        await context.SaveChangesAsync(token);
    }
}
