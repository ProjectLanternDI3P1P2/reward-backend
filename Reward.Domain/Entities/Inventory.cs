using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Domain.Entities;

public sealed class Inventory
{
    public const int MaximumItemSlots = 40;
    public const int MaximumPotionSlots = 20;

    /// <summary>
    /// The most units of a stackable item, such as a potion, in a bag: they all go in one slot.
    /// </summary>
    public const int MaximumStackSize = 32;
    public Guid Id { get; set; }
    public Guid HeroId { get; set; }
    public int ItemCapacity { get; set; }
    public int PotionCapacity { get; set; }

    /// <summary>The run whose entry last refilled the flasks; null before the first.</summary>
    public Guid? FlasksRunId { get; set; }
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

        // One stack per stackable item: a second one would split what it holds.
        if (
            itemInstance.Item.Stackable
            && (
                itemInstance.Quantity > MaximumStackSize
                || ItemInstances.Any(held => held.ItemId == itemInstance.ItemId)
            )
        )
        {
            throw new InventoryCapacityExceededException(itemInstance.Item.Name, MaximumStackSize);
        }

        ItemInstances.Add(itemInstance);
    }

    /// <summary>
    /// Adds a stackable item to the stack the bag already holds, which takes no slot, or opens
    /// it. Returns the stack, whose quantity is what it holds in total.
    /// </summary>
    public IReadOnlyList<ItemInstance> ReceiveInStacks(ItemInstance itemInstance)
    {
        ArgumentNullException.ThrowIfNull(itemInstance);
        ItemInstance? held = itemInstance.Item.Stackable
            ? ItemInstances.FirstOrDefault(held => held.ItemId == itemInstance.ItemId)
            : null;
        if (held is null)
        {
            Receive(itemInstance);
            return [itemInstance];
        }

        // ponytail: a stack on sale is told by its Reserved status. No use case lists items
        // yet: the one that does must reserve the stack, or check the listings here.
        if (
            held.Status != ItemInstanceStatus.Available
            || held.Quantity + itemInstance.Quantity > MaximumStackSize
        )
        {
            throw new InventoryCapacityExceededException(itemInstance.Item.Name, MaximumStackSize);
        }

        held.Quantity += itemInstance.Quantity;
        held.UpdatedAt = itemInstance.UpdatedAt;
        return [held];
    }

    /// <summary>
    /// Gives the flasks back at a run entry, once per run: each one is set to its charges, never
    /// added to. A flask the bag lacks opens a stack; one that finds no free potion slot is
    /// skipped. Returns the flask stacks, or null when this run already refilled them.
    /// </summary>
    public IReadOnlyList<ItemInstance>? RefillFlasks(
        Guid runId,
        IReadOnlyDictionary<Item, int> charges,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(charges);
        if (FlasksRunId == runId)
        {
            return null;
        }

        List<ItemInstance> stacks = [];
        foreach ((Item flask, int count) in charges)
        {
            ItemInstance? held = ItemInstances.FirstOrDefault(held => held.ItemId == flask.Id);
            if (held is not null)
            {
                held.Quantity = count;
                held.UpdatedAt = now;
            }
            else if (CountOccupiedSlots(potions: true) < GetCapacity(potions: true))
            {
                held = new ItemInstance
                {
                    Id = Guid.NewGuid(),
                    ItemId = flask.Id,
                    Item = flask,
                    InventoryId = Id,
                    Inventory = this,
                    Status = ItemInstanceStatus.Available,
                    Quantity = count,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                Receive(held);
            }
            else
            {
                continue;
            }

            stacks.Add(held);
        }

        FlasksRunId = runId;
        UpdatedAt = now;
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

    // Potions and vials share the potion slots.
    private static bool IsPotion(string categoryLabel) =>
        categoryLabel.ToItemCategory().IsConsumable();
}
