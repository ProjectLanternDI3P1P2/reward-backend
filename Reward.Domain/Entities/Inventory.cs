using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Domain.Entities;

public sealed class Inventory
{
    public const int MaximumItemSlots = 40;
    public const int MaximumPotionSlots = 20;
    public Guid Id { get; set; }
    public Guid HeroId { get; set; }
    public int ItemCapacity { get; set; }
    public int PotionCapacity { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public ICollection<ItemInstance> ItemInstances { get; set; } = new List<ItemInstance>();
    public ICollection<InventorySnapshot> Snapshots { get; set; } = new List<InventorySnapshot>();

    /// <summary>The empty bag every hero starts with, at full capacity.</summary>
    public static Inventory CreateEmpty(Guid heroId, DateTimeOffset now) =>
        new()
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemCapacity = MaximumItemSlots,
            PotionCapacity = MaximumPotionSlots,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public void Receive(ItemInstance itemInstance)
    {
        ArgumentNullException.ThrowIfNull(itemInstance);

        bool isPotion = IsPotion(itemInstance.Item.Category.Label);
        int occupiedSlots = CountOccupiedSlots(isPotion);
        int capacity = GetCapacity(isPotion);

        if (occupiedSlots >= capacity)
        {
            string slotType = isPotion ? "potion" : "item";
            throw new InventoryCapacityExceededException(slotType, capacity);
        }

        ItemInstances.Add(itemInstance);
    }

    /// <summary>Number of potion slots (or non-potion slots) currently occupied.</summary>
    public int CountOccupiedSlots(bool potions) =>
        ItemInstances.Count(instance => IsPotion(instance.Item.Category.Label) == potions);

    /// <summary>Effective capacity for potions (or non-potion items), capped by the game rules.</summary>
    public int GetCapacity(bool potions) =>
        potions
            ? Math.Min(PotionCapacity, MaximumPotionSlots)
            : Math.Min(ItemCapacity, MaximumItemSlots);

    private static bool IsPotion(string categoryLabel) =>
        categoryLabel.ToItemCategory() == ItemCategory.Potion;
}
