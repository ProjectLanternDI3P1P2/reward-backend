namespace Reward.Application.Authorization;

/// <summary>
/// A request that reads or changes data of one hero. When it comes from a player, the hero
/// must belong to that player (<see cref="HeroOwnershipBehavior{TRequest,TResponse}"/>).
/// </summary>
public interface IHeroOwnedRequest
{
    Guid HeroId { get; }
}
