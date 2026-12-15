namespace Reward.Domain.Entities;

/// <summary>A combat's permanent roll and its durable, independently deliverable event.</summary>
public sealed class CombatXpRoll
{
    public required Guid CombatId { get; init; }
    public required Guid RunId { get; init; }
    public required DateTimeOffset OccurredAtUtc { get; init; }
    public required long Amount { get; init; }
    public required int FormulaVersion { get; init; }
    public required Guid MessageId { get; init; }
    public required byte[] Payload { get; init; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
}
