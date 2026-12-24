namespace Reward.Domain.Entities;

/// <summary>One immutable receipt per winning combat, including wins without beneficiaries.</summary>
public sealed class CombatRewardConfirmation
{
    public required Guid CombatId { get; init; }
    public required Guid MessageId { get; init; }
    public required DateTimeOffset ConfirmedAt { get; init; }
    public required byte[] Payload { get; init; }
    public DateTimeOffset? PublishedAt { get; set; }
}
