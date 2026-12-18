namespace Reward.Domain.Entities;

public sealed class ConsumableUse
{
    public Guid Id { get; set; }
    public Guid HeroId { get; set; }
    public Guid? ItemInstanceId { get; set; }

    /// <summary>
    /// Keeps the effects known after the last unit removed the instance. Null on uses recorded
    /// before this column.
    /// </summary>
    public Guid? ItemId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public int RemainingQuantity { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ItemInstance? ItemInstance { get; set; }
    public Item? Item { get; set; }
}
