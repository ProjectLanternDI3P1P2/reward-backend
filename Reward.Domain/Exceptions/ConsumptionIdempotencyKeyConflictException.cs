namespace Reward.Domain.Exceptions;

/// <summary>The supplied idempotency key already belongs to a different consumption.</summary>
public sealed class ConsumptionIdempotencyKeyConflictException()
    : DomainException("The idempotency key belongs to a different consumption.");
