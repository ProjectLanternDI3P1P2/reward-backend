using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Domain.Services;

/// <summary>
/// Selects the loot of a boss: the regular draws of its loot table, plus one equipment item
/// of Rare rarity or higher when those draws did not already yield one.
/// </summary>
public sealed class BossLootSelectionService(LootSelectionService lootSelection)
{
    private static readonly int MinimumGuaranteedRank = ItemRarity.Rare.ToRank();

    public const int SignatureChancePercent = 3;

    // Keyed by the definition frozen in Combat, never by display name, dungeon seed or floor.
    public static readonly Guid MagmaBehemoth = Guid.Parse("0d89a169-cfa8-4c0f-8e27-59e1cedbb207");
    public static readonly Guid CryptSovereign = Guid.Parse("0d89a169-cfa8-4c0f-8e27-59e1cedbb208");
    public static readonly Guid AbyssalTyrant = Guid.Parse("0d89a169-cfa8-4c0f-8e27-59e1cedbb209");

    private static readonly Dictionary<Guid, string[]> Pools = new()
    {
        [MagmaBehemoth] =
        [
            "boss-last-veil",
            "boss-lanternheart",
            "boss-last-gate-pike",
            "boss-emberheart",
            "boss-crown-thorns",
            "boss-bastion",
            "boss-titan",
            "boss-cinderblade",
            "boss-slagplate",
            "boss-caldera",
        ],
        [CryptSovereign] =
        [
            "boss-rootbinder",
            "boss-moonwake",
            "boss-wayfarer",
            "boss-verdant-vigil",
            "boss-soulreaver",
            "boss-bloodpact",
            "boss-votive",
            "boss-dirge",
            "boss-wraith",
            "boss-requiem",
        ],
        [AbyssalTyrant] =
        [
            "boss-stormbranch",
            "boss-hollowwatch",
            "boss-deepwarden-spear",
            "boss-riftlord-halberd",
            "boss-singularity",
            "boss-eclipse",
            "boss-breakwater",
            "boss-tidecaller",
            "boss-trident",
            "boss-nightcurrent",
        ],
    };

    public IReadOnlyList<SelectedLootItem> Select(LootTable table, Guid? monsterDefinitionId = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        var ordinary = LootSelectionService.OrdinaryLoot(table);
        LootTable guaranteedTable = CreateGuaranteedTable(ordinary);
        var drawn = lootSelection.Select(ordinary).ToList();
        var index = drawn.FindIndex(s => IsGuaranteedLoot(s.Item));

        // One roll for the entire party. Replace one guaranteed unit instead of inflating the
        // number of items. A missing definition (old event) can only award ordinary equipment.
        if (
            monsterDefinitionId is Guid id
            && Pools.TryGetValue(id, out var pool)
            && lootSelection.DrawIndex(100) < SignatureChancePercent
        )
        {
            var code = pool[lootSelection.DrawIndex(pool.Length)];
            var signature = table
                .RarityRules.SelectMany(rule => rule.Entries)
                .Select(entry => entry.Item)
                .FirstOrDefault(item => item.CatalogueCode == code && IsGuaranteedLoot(item));
            if (signature is not null)
            {
                if (index >= 0)
                {
                    var existing = drawn[index];
                    if (existing.Quantity == 1)
                        drawn.RemoveAt(index);
                    else
                        drawn[index] = existing with { Quantity = existing.Quantity - 1 };
                }
                drawn.Add(new SelectedLootItem(signature, 1));
                return drawn.OrderBy(s => s.Item.Id).ToArray();
            }
        }
        if (index < 0)
            drawn.Add(lootSelection.Select(guaranteedTable).Single());
        return drawn.OrderBy(s => s.Item.Id).ToArray();
    }

    // Builds a throwaway single-draw view of the table that keeps only the qualifying entries.
    // It reuses the table's weights and quantity ranges and is never attached to the database.
    private static LootTable CreateGuaranteedTable(LootTable table)
    {
        var guaranteedTable = new LootTable
        {
            Id = table.Id,
            Name = table.Name,
            Floor = table.Floor,
            Difficulty = table.Difficulty,
            SourceType = table.SourceType,
            DrawCount = 1,
        };

        foreach (LootRarityRule rule in table.RarityRules)
        {
            List<LootTableEntry> entries = rule
                .Entries.Where(entry => entry.Item is not null && IsGuaranteedLoot(entry.Item))
                .ToList();
            if (entries.Count > 0)
            {
                guaranteedTable.RarityRules.Add(
                    new LootRarityRule
                    {
                        Id = rule.Id,
                        RarityId = rule.RarityId,
                        Weight = rule.Weight,
                        Entries = entries,
                    }
                );
            }
        }

        if (guaranteedTable.RarityRules.Count == 0)
        {
            throw new InvalidLootTableException(
                $"Loot table '{table.Id}' has no equipment item of Rare rarity or higher to guarantee."
            );
        }

        return guaranteedTable;
    }

    private static bool IsGuaranteedLoot(Item item) =>
        IsEquipment(item) && item.Rarity is { Rank: var rank } && rank >= MinimumGuaranteedRank;

    // Equipment is any known category that is not a consumable. A category outside the known
    // ones is managed from the catalogue only and carries no equipment rule.
    private static bool IsEquipment(Item item) =>
        Enum.GetValues<ItemCategory>()
            .Where(category =>
                string.Equals(
                    category.ToCode(),
                    item.Category?.Label,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .Any(category => !category.IsConsumable());
}
