namespace Reward.Domain.Exceptions;

public sealed class RunInventoryException(string message) : DomainException(message);
