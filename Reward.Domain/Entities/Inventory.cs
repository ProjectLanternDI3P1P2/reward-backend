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
        int occupiedSlots = ItemInstances.Count(instance =>
            IsPotion(instance.Item.Category.Label) == isPotion
        );
        int capacity = isPotion
            ? Math.Min(PotionCapacity, MaximumPotionSlots)
            : Math.Min(ItemCapacity, MaximumItemSlots);

        if (occupiedSlots >= capacity)
        {
            string slotType = isPotion ? "potion" : "item";
            throw new InventoryCapacityExceededException(slotType, capacity);
        }

        ItemInstances.Add(itemInstance);
    }

    private static bool IsPotion(string categoryLabel) =>
        categoryLabel.ToItemCategory() == ItemCategory.Potion;
}
