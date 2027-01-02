using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.GetHeroInventory;

public sealed record HeroInventory(
    Guid HeroId,
    IReadOnlyList<InventoryItem> Items,
    IReadOnlyList<InventoryItem> Consumables,
    InventoryCapacity? Capacity = null
)
{
    /// <summary>Base damage of the weapon in the right hand, or zero when unarmed.</summary>
    public int ActiveWeaponBaseDamage { get; init; }
}

public sealed record InventoryItem(
    Guid Id,
    string Type,
    string Name,
    string Rarity,
    string State,
    int Quantity,
    bool IsEquipped,
    bool IsReserved
)
{
    /// <summary>Slots this item currently occupies for the hero.</summary>
    public IReadOnlyList<InventorySlot> EquippedSlots { get; init; } = [];

    /// <summary>
    /// Slots the player may choose when equipping this item. Empty when the item
    /// category cannot be equipped.
    /// </summary>
    public IReadOnlyList<InventorySlot> CompatibleSlots { get; init; } = [];

    /// <summary>
    /// Bonuses the item gives the hero who equips it (ATTACK, DEFENSE, MAX_HP…).
    /// Empty for consumables and items without stats.
    /// </summary>
    public IReadOnlyList<InventoryItemStat> Stats { get; init; } = [];

    public WeaponScaling? Scaling { get; init; }
    public int BaseDamage { get; init; }
    public bool TwoHanded { get; init; }
    public Reward.Domain.Services.PowerSpec? Power { get; init; }
    public string VisualKey { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public int LevelRequired { get; init; }

    /// <summary>What a consumable does when used. Empty for other items.</summary>
    public IReadOnlyList<InventoryItemEffect> Effects { get; init; } = [];

    /// <summary>
    /// Why this hero cannot equip the item ("Requires level 5", "Not for your class"), or
    /// <c>null</c>: also for consumables, items that cannot be equipped, equipped items, and
    /// when the hero was not verified for this request.
    /// </summary>
    public string? EquipBlockReason { get; init; }
}

/// <summary>One stat bonus of an item, e.g. ATTACK +4 (type FLAT).</summary>
public sealed record InventoryItemStat(string Stat, decimal Value, string Type);

/// <summary>One effect of a consumable, e.g. RESTORE_HP 25 PERCENT, instant (0 turns).</summary>
public sealed record InventoryItemEffect(
    string Effect,
    string ValueType,
    decimal Value,
    int DurationTurns
);

/// <summary>An equipment slot, identified by the id the equip command expects.</summary>
public sealed record InventorySlot(Guid Id, string Name);

/// <summary>Used and maximum capacity, counted per inventory slot type.</summary>
public sealed record InventoryCapacity(CapacityUsage Items, CapacityUsage Potions);

public sealed record CapacityUsage(int Used, int Limit);
