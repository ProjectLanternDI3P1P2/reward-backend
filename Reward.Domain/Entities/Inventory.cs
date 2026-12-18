using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Domain.Entities;

public sealed class Inventory
{
    public const int MaximumItemSlots = 40;
    public const int MaximumPotionSlots = 20;

    /// <summary>The most units of a stackable item, such as a potion, in one slot.</summary>
    public const int MaximumStackSize = 16;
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
    /// Fills the stacks of the same stackable item already in the bag, which takes no slot, then
    /// opens new ones for the rest. Returns the stacks that received something; their quantity is
    /// what they hold in total.
    /// </summary>
    public IReadOnlyList<ItemInstance> ReceiveInStacks(ItemInstance itemInstance)
    {
        ArgumentNullException.ThrowIfNull(itemInstance);
        if (!itemInstance.Item.Stackable)
        {
            Receive(itemInstance);
            return [itemInstance];
        }

        // ponytail: a stack on sale is told by its Reserved status. No use case lists items
        // yet: the one that does must reserve the stack, or check the listings here.
        List<ItemInstance> stacks = [];
        foreach (
            ItemInstance held in ItemInstances
                .Where(held =>
                    held.ItemId == itemInstance.ItemId
                    && held.Status == ItemInstanceStatus.Available
                    && held.Quantity < MaximumStackSize
                )
                .OrderBy(held => held.CreatedAt)
                .ThenBy(held => held.Id)
                .ToList()
        )
        {
            int moved = Math.Min(MaximumStackSize - held.Quantity, itemInstance.Quantity);
            held.Quantity += moved;
            held.UpdatedAt = itemInstance.UpdatedAt;
            stacks.Add(held);
            itemInstance.Quantity -= moved;
            if (itemInstance.Quantity == 0)
            {
                return stacks;
            }
        }

        while (itemInstance.Quantity > MaximumStackSize)
        {
            var full = new ItemInstance
            {
                Id = Guid.NewGuid(),
                ItemId = itemInstance.ItemId,
                InventoryId = itemInstance.InventoryId,
                Item = itemInstance.Item,
                Inventory = itemInstance.Inventory,
                Status = itemInstance.Status,
                Quantity = MaximumStackSize,
                CreatedAt = itemInstance.CreatedAt,
                UpdatedAt = itemInstance.UpdatedAt,
            };
            Receive(full);
            stacks.Add(full);
            itemInstance.Quantity -= MaximumStackSize;
        }

        Receive(itemInstance);
        stacks.Add(itemInstance);
        return stacks;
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
