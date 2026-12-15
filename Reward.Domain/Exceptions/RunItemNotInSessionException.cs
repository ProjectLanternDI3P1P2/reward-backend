namespace Reward.Domain.Exceptions;

/// <summary>The requested item does not belong to the run inventory session.</summary>
public sealed class RunItemNotInSessionException(Guid itemId, Guid sessionId)
    : DomainException($"Run item '{itemId}' does not belong to session '{sessionId}'.");
