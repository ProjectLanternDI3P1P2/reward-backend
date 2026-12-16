namespace Reward.Domain.Exceptions;

/// <summary>A persisted baseline has no run session and cannot be recreated from current inventory.</summary>
public sealed class RunInventorySnapshotWithoutSessionException(Guid heroId, Guid runId)
    : DomainException(
        $"Hero '{heroId}' has an inventory snapshot without a session for run '{runId}'."
    );
