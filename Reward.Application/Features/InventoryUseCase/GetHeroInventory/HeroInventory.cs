namespace Reward.Application.Features.InventoryUseCase.GetHeroInventory;

public sealed record HeroInventory(
    Guid HeroId,
    IReadOnlyList<InventoryItem> Items,
    IReadOnlyList<InventoryItem> Consumables,
    InventoryCapacity? Capacity = null
);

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
}

/// <summary>One stat bonus of an item, e.g. ATTACK +4 (type FLAT).</summary>
public sealed record InventoryItemStat(string Stat, decimal Value, string Type);

/// <summary>An equipment slot, identified by the id the equip command expects.</summary>
public sealed record InventorySlot(Guid Id, string Name);

/// <summary>Used and maximum capacity, counted per inventory slot type.</summary>
public sealed record InventoryCapacity(CapacityUsage Items, CapacityUsage Potions);

public sealed record CapacityUsage(int Used, int Limit);
