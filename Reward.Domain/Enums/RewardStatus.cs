namespace Reward.Domain.Enums;

public enum RewardStatus
{
    Pending,
    Applied,
    Failed,

    /// <summary>A reserved reward that was cancelled before being confirmed (compensation).</summary>
    Released,
}
