using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Domain.Entities;

public sealed class RunItemState
{
    public Guid Id { get; set; }
    public Guid RunInventorySessionId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? ItemInstanceId { get; set; }
    public int Quantity { get; set; }
    public string State { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }
    public RunInventorySession RunInventorySession { get; set; } = null!;
    public Item Item { get; set; } = null!;
    public ItemInstance? ItemInstance { get; set; }

    public bool IsAvailableConsumable =>
        Quantity > 0
        && string.Equals(
            State,
            ItemInstanceStatus.Available.ToCode(),
            StringComparison.OrdinalIgnoreCase
        )
        && Item.Category.Label.TryToItemCategory() is ItemCategory category
        && category.IsConsumable();

    public void Consume(DateTimeOffset now)
    {
        if (!IsAvailableConsumable)
        {
            throw new ItemNotConsumableException("The run item is not an available consumable.");
        }

        Quantity--;
        if (Quantity == 0)
        {
            State = ItemInstanceStatus.Consumed.ToCode();
        }

        UpdatedAt = now;
    }
}
