using Reward.Domain.Enums;

namespace Reward.Domain.Services;

/// <summary>A flat bonus an item gives the hero who equips it.</summary>
public sealed record ItemStat(string Stat, decimal Value);

/// <summary>
/// The stats every equippable item carries, from its category and rarity. They use the
/// names of the statistics Combat fights with (Player's combatant snapshot: MAX_HP,
/// MAX_MANA, ATTACK, DEFENSE, SPEED), so an equipped item can raise them in the dungeon.
/// Kept in one place because the balance is expected to change.
/// </summary>
public static class ItemStatRules
{
    public const string MaxHp = "MAX_HP";
    public const string MaxMana = "MAX_MANA";
    public const string Attack = "ATTACK";
    public const string Defense = "DEFENSE";
    public const string Speed = "SPEED";

    /// <summary>Modifier type of every stat here: added as is to the hero's value.</summary>
    public const string FlatType = "FLAT";

    /// <summary>
    /// The bonuses of an item of this category and rarity rank (1 = common … 5 = legendary).
    /// Consumables have none: their effect is applied when they are used.
    /// </summary>
    public static IReadOnlyList<ItemStat> For(ItemCategory category, int rarityRank)
    {
        int rank = Math.Clamp(rarityRank, 1, 5);
        return category switch
        {
            ItemCategory.Weapon or ItemCategory.Sword => [new(Attack, 2 * rank)],
            ItemCategory.TwoHandedSword => [new(Attack, 3 * rank), new(Speed, -1)],
            ItemCategory.Armor => [new(Defense, 2 * rank), new(MaxHp, 5 * rank)],
            ItemCategory.Shield => [new(Defense, 3 * rank)],
            ItemCategory.Ring => [new(Attack, rank), new(Speed, rank)],
            ItemCategory.Amulet => [new(MaxHp, 4 * rank), new(MaxMana, 3 * rank)],
            _ => [],
        };
    }
}
