namespace Reward.Domain.Entities;

public sealed class RunConsumableUse
{
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid RunInventorySessionId { get; set; }
    public Guid RunItemStateId { get; set; }
    public int RemainingQuantity { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
