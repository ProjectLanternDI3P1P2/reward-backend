namespace Reward.Domain.Exceptions;

/// <summary>The hero has not captured an inventory snapshot for the requested run.</summary>
public sealed class RunInventorySessionNotFoundException(Guid heroId, Guid runId)
    : DomainException($"Hero '{heroId}' has no inventory session for run '{runId}'.");
