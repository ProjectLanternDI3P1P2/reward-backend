namespace Reward.Domain.Exceptions;

/// <summary>The run inventory session is closed or otherwise unavailable for mutation.</summary>
public sealed class RunInventorySessionNotActiveException(Guid sessionId)
    : DomainException($"Run inventory session '{sessionId}' is not active.");
