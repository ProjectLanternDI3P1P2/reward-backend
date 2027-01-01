namespace Reward.Domain.Enums;

public static class EnumCodeExtensions
{
    public static string ToCode<TEnum>(this TEnum value)
        where TEnum : struct, Enum => value.ToString().ToUpperInvariant();

    public static string ToCode(this ItemCategory category) =>
        category switch
        {
            ItemCategory.Weapon => "WEAPON",
            ItemCategory.Sword => "SWORD",
            ItemCategory.TwoHandedSword => "TWO_HANDED_SWORD",
            ItemCategory.Bow => "BOW",
            ItemCategory.Spear => "SPEAR",
            ItemCategory.Halberd => "HALBERD",
            ItemCategory.Armor => "ARMOR",
            ItemCategory.Shield => "SHIELD",
            ItemCategory.Ring => "RING",
            ItemCategory.Amulet => "AMULET",
            ItemCategory.Potion => "POTION",
            ItemCategory.Vial => "VIAL",
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };

    public static string ToCode(this EquipmentSlotName slot) =>
        slot switch
        {
            EquipmentSlotName.RightHand => "RIGHT_HAND",
            EquipmentSlotName.LeftHand => "LEFT_HAND",
            EquipmentSlotName.Body => "BODY",
            EquipmentSlotName.Jewelry1 => "JEWELRY_1",
            EquipmentSlotName.Jewelry2 => "JEWELRY_2",
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
        };

    public static string ToCode(this RewardDistribution distribution) =>
        distribution switch
        {
            RewardDistribution.Individual => "INDIVIDUAL",
            RewardDistribution.Unique => "UNIQUE",
            RewardDistribution.SharedPerParticipant => "SHARED_PER_PARTICIPANT",
            _ => throw new ArgumentOutOfRangeException(nameof(distribution), distribution, null),
        };

    public static string ToCode(this ConsumableEffectCode effect) =>
        effect switch
        {
            ConsumableEffectCode.RestoreHp => "RESTORE_HP",
            ConsumableEffectCode.RestoreMana => "RESTORE_MANA",
            ConsumableEffectCode.RegenHp => "REGEN_HP",
            ConsumableEffectCode.BuffAttack => "BUFF_ATTACK",
            ConsumableEffectCode.BuffDefense => "BUFF_DEFENSE",
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, null),
        };

    public static ItemCategory ToItemCategory(this string code) =>
        code.TryToItemCategory()
        ?? throw new InvalidOperationException($"Unknown item category '{code}'.");

    public static ItemCategory? TryToItemCategory(this string code) =>
        code.ToUpperInvariant() switch
        {
            "WEAPON" => ItemCategory.Weapon,
            "SWORD" => ItemCategory.Sword,
            "TWO_HANDED_SWORD" => ItemCategory.TwoHandedSword,
            "BOW" => ItemCategory.Bow,
            "SPEAR" => ItemCategory.Spear,
            "HALBERD" => ItemCategory.Halberd,
            "ARMOR" => ItemCategory.Armor,
            "SHIELD" => ItemCategory.Shield,
            "RING" => ItemCategory.Ring,
            "AMULET" => ItemCategory.Amulet,
            "POTION" => ItemCategory.Potion,
            "VIAL" => ItemCategory.Vial,
            _ => null,
        };

    public static RewardDistribution ToRewardDistribution(this string code) =>
        code.ToUpperInvariant() switch
        {
            "INDIVIDUAL" => RewardDistribution.Individual,
            "UNIQUE" => RewardDistribution.Unique,
            "SHARED_PER_PARTICIPANT" => RewardDistribution.SharedPerParticipant,
            _ => throw new InvalidOperationException($"Unknown reward distribution '{code}'."),
        };

    public static CombatModifierStat? TryToCombatModifierStat(this string code) =>
        code.ToUpperInvariant() switch
        {
            "ATTACK" => CombatModifierStat.Attack,
            "DEFENSE" => CombatModifierStat.Defense,
            "SPEED" => CombatModifierStat.Speed,
            "MAX_HP" => CombatModifierStat.MaxHp,
            "MAX_MANA" => CombatModifierStat.MaxMana,
            "STRENGTH" => CombatModifierStat.Strength,
            "ENDURANCE" => CombatModifierStat.Endurance,
            "AGILITY" => CombatModifierStat.Agility,
            "INTELLIGENCE" => CombatModifierStat.Intelligence,
            "MAGIC_POWER" => CombatModifierStat.MagicPower,
            "CRIT_CHANCE" => CombatModifierStat.CritChance,
            "CRIT_DAMAGE" => CombatModifierStat.CritDamage,
            "PENETRATION" => CombatModifierStat.Penetration,
            "LIFE_STEAL" => CombatModifierStat.LifeSteal,
            "ACCURACY" => CombatModifierStat.Accuracy,
            "EXECUTION" => CombatModifierStat.Execution,
            "MAGIC_RESISTANCE" => CombatModifierStat.MagicResistance,
            "BLOCK_CHANCE" => CombatModifierStat.BlockChance,
            "BLOCK_POWER" => CombatModifierStat.BlockPower,
            "DODGE" => CombatModifierStat.Dodge,
            "HP_REGEN" => CombatModifierStat.HpRegen,
            "THORNS" => CombatModifierStat.Thorns,
            "MANA_REGEN" => CombatModifierStat.ManaRegen,
            "MANA_COST_REDUCTION" => CombatModifierStat.ManaCostReduction,
            "HEALING_POWER" => CombatModifierStat.HealingPower,
            "HEALING_RECEIVED" => CombatModifierStat.HealingReceived,
            "INITIATIVE" => CombatModifierStat.Initiative,
            "STATUS_RESISTANCE" => CombatModifierStat.StatusResistance,
            "EFFECT_DURATION" => CombatModifierStat.EffectDuration,
            _ => null,
        };

    public static CombatModifierType? TryToCombatModifierType(this string code) =>
        code.ToUpperInvariant() switch
        {
            "FLAT" => CombatModifierType.Flat,
            "PERCENT" => CombatModifierType.Percent,
            _ => null,
        };

    public static CombatModifierType ToCombatModifierType(this string code) =>
        code.TryToCombatModifierType()
        ?? throw new InvalidOperationException($"Unknown combat modifier type '{code}'.");

    public static ConsumableEffectCode ToConsumableEffectCode(this string code) =>
        code.ToUpperInvariant() switch
        {
            "RESTORE_HP" => ConsumableEffectCode.RestoreHp,
            "RESTORE_MANA" => ConsumableEffectCode.RestoreMana,
            "REGEN_HP" => ConsumableEffectCode.RegenHp,
            "BUFF_ATTACK" => ConsumableEffectCode.BuffAttack,
            "BUFF_DEFENSE" => ConsumableEffectCode.BuffDefense,
            _ => throw new InvalidOperationException($"Unknown consumable effect code '{code}'."),
        };

    public static bool IsWeapon(this ItemCategory category) =>
        category
            is ItemCategory.Weapon
                or ItemCategory.Sword
                or ItemCategory.TwoHandedSword
                or ItemCategory.Bow
                or ItemCategory.Spear
                or ItemCategory.Halberd;

    public static bool IsConsumable(this ItemCategory category) =>
        category is ItemCategory.Potion or ItemCategory.Vial;
}
