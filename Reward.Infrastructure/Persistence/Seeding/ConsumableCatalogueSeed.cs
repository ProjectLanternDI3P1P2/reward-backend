using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Infrastructure.Persistence.Seeding;

public static class ConsumableCatalogueSeed
{
    public static readonly Guid HealthPotionId = Guid.Parse("cb000000-0000-4000-8000-000000000011");
    public static readonly Guid ManaPotionId = Guid.Parse("cb000000-0000-4000-8000-000000000012");
    public static readonly Guid RegenerationPotionId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000013"
    );
    public static readonly Guid StrengthVialId = Guid.Parse("cb000000-0000-4000-8000-000000000014");
    public static readonly Guid ProtectionVialId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000015"
    );

    /// <summary>The flasks every hero gets back at each dungeon entry; never looted.</summary>
    public static readonly Guid LifeFlaskId = Flasks.LifeFlaskId;
    public static readonly Guid MoonlightFlaskId = Flasks.MoonlightFlaskId;

    private sealed record Definition(
        Guid Id,
        string Name,
        string Description,
        ItemCategory Category,
        ItemRarity Rarity,
        ConsumableEffectCode Effect,
        CombatModifierType ValueType,
        decimal Value,
        int DurationTurns,
        int LootWeight
    );

    private static readonly Definition[] Definitions =
    [
        new(
            HealthPotionId,
            "Health potion",
            "A bitter red draught. Restores a quarter of your health.",
            ItemCategory.Potion,
            ItemRarity.Common,
            ConsumableEffectCode.RestoreHp,
            CombatModifierType.Percent,
            25,
            0,
            4
        ),
        new(
            ManaPotionId,
            "Mana potion",
            "A cold blue tonic. Restores a quarter of your mana.",
            ItemCategory.Potion,
            ItemRarity.Common,
            ConsumableEffectCode.RestoreMana,
            CombatModifierType.Percent,
            25,
            0,
            4
        ),
        new(
            RegenerationPotionId,
            "Regeneration potion",
            "A slow green brew. Heals a little of your health each turn for three turns.",
            ItemCategory.Potion,
            ItemRarity.Uncommon,
            ConsumableEffectCode.RegenHp,
            CombatModifierType.Percent,
            10,
            3,
            2
        ),
        new(
            StrengthVialId,
            "Strength vial",
            "A fiery amber drop. Raises your attack by a fifth for three turns.",
            ItemCategory.Vial,
            ItemRarity.Uncommon,
            ConsumableEffectCode.BuffAttack,
            CombatModifierType.Percent,
            20,
            3,
            1
        ),
        new(
            ProtectionVialId,
            "Protection vial",
            "A thick grey drop. Raises your defense by a fifth for three turns.",
            ItemCategory.Vial,
            ItemRarity.Rare,
            ConsumableEffectCode.BuffDefense,
            CombatModifierType.Percent,
            20,
            3,
            1
        ),
        // A loot weight of 0: no table drops them.
        new(
            LifeFlaskId,
            "Life Flask",
            "A small flask of red light. Restores 40% of your health. Refilled each time you enter the dungeon.",
            ItemCategory.Potion,
            ItemRarity.Common,
            ConsumableEffectCode.RestoreHp,
            CombatModifierType.Percent,
            40,
            0,
            0
        ),
        new(
            MoonlightFlaskId,
            "Moonlight Flask",
            "A pale flask that holds moonlight. Restores 40% of your mana. Refilled each time you enter the dungeon.",
            ItemCategory.Potion,
            ItemRarity.Common,
            ConsumableEffectCode.RestoreMana,
            CombatModifierType.Percent,
            40,
            0,
            0
        ),
    ];

    internal static IReadOnlyDictionary<Guid, int> LootWeights { get; } =
        Definitions.ToDictionary(definition => definition.Id, definition => definition.LootWeight);

    internal static async Task<IReadOnlyList<Item>> SeedAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        Guid[] ids = Definitions.Select(definition => definition.Id).ToArray();
        Dictionary<Guid, Item> items = await context
            .Items.Include(item => item.Rarity)
            .Where(item => ids.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        await DataSeeder.FillEmptyDescriptionsAsync(
            context,
            Definitions.ToDictionary(
                definition => definition.Id,
                definition => definition.Description
            ),
            cancellationToken
        );
        foreach (var definition in Definitions.Where(x => items.ContainsKey(x.Id)))
            items[definition.Id].VisualKey =
                definition.Id == LifeFlaskId || definition.Id == MoonlightFlaskId ? "flask"
                : definition.Category == ItemCategory.Vial ? "vial"
                : "potion";
        await context.SaveChangesAsync(cancellationToken);
        if (items.Count == ids.Length)
        {
            return items.Values.ToList();
        }

        Dictionary<string, Category> categories = await context.Categories.ToDictionaryAsync(
            category => category.Label,
            cancellationToken
        );
        Dictionary<string, Rarity> rarities = await context.Rarities.ToDictionaryAsync(
            rarity => rarity.Label,
            cancellationToken
        );
        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (
            Definition definition in Definitions.Where(definition =>
                !items.ContainsKey(definition.Id)
            )
        )
        {
            var item = new Item
            {
                Id = definition.Id,
                Name = definition.Name,
                Description = definition.Description,
                VisualKey =
                    definition.Id == LifeFlaskId || definition.Id == MoonlightFlaskId ? "flask"
                    : definition.Category == ItemCategory.Vial ? "vial"
                    : "potion",
                Category = categories[definition.Category.ToCode()],
                Rarity = rarities[definition.Rarity.ToString()],
                Stackable = true,
                LevelRequired = 1,
                CreatedAt = now,
                UpdatedAt = now,
                Effects =
                [
                    new ItemEffect(
                        definition.Effect,
                        definition.ValueType,
                        definition.Value,
                        definition.DurationTurns
                    ),
                ],
            };
            items.Add(item.Id, item);
            context.Items.Add(item);
        }

        await context.SaveChangesAsync(cancellationToken);
        return items.Values.ToList();
    }
}
