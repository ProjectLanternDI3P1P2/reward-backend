using Reward.Application.Ports;

namespace Reward.Application.Authorization;

/// <summary>
/// Per-request holder of the hero verified by <see cref="HeroOwnershipBehavior{TRequest,TResponse}"/>,
/// so a handler that needs the profile (equip eligibility) does not ask Player a second time.
/// </summary>
public sealed class HeroAccessContext
{
    public HeroProfile? VerifiedHero { get; set; }
}
