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

    /// <summary>
    /// Puts the item with the stack of the same item already in the bag, which takes no slot,
    /// or else in a slot of its own. Returns the stack that now holds it.
    /// </summary>
    public ItemInstance ReceiveInStack(ItemInstance itemInstance)
    {
        ArgumentNullException.ThrowIfNull(itemInstance);

        // ponytail: a stack on sale is told by its Reserved status. No use case lists items
        // yet: the one that does must reserve the stack, or check the listings here.
        ItemInstance? stack = itemInstance.Item.Stackable
            ? ItemInstances.FirstOrDefault(held =>
                held.ItemId == itemInstance.ItemId && held.Status == ItemInstanceStatus.Available
            )
            : null;
        if (stack is null)
        {
            Receive(itemInstance);
            return itemInstance;
        }

        stack.Quantity += itemInstance.Quantity;
        stack.UpdatedAt = itemInstance.UpdatedAt;
        return stack;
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
