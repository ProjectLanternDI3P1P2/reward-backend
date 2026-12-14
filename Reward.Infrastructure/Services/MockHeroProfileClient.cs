using Microsoft.Extensions.Logging;
using Reward.Application.Ports;

namespace Reward.Infrastructure.Services;

/// <summary>
/// Local stand-in for Player's GetOwnedHero while it is not implemented. Knows the three seeded
/// test heroes and treats every authenticated user as their owner. Enabled only by
/// Grpc:Player:UseDevelopmentMock, never in a deployed environment.
/// </summary>
public sealed class MockHeroProfileClient(ILogger<MockHeroProfileClient> logger)
    : IHeroProfileClient
{
    private static readonly IReadOnlyDictionary<Guid, HeroProfile> Heroes = new Dictionary<
        Guid,
        HeroProfile
    >
    {
        [Guid.Parse("11111111-1111-1111-1111-111111111111")] = new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            3,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "WARRIOR" }
        ),
        [Guid.Parse("22222222-2222-2222-2222-222222222222")] = new(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            3,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MAGE" }
        ),
        [Guid.Parse("33333333-3333-3333-3333-333333333333")] = new(
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            2,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ROGUE" }
        ),
    };

    public Task<HeroProfile?> GetOwnedHeroAsync(
        string externalUserId,
        Guid heroId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        HeroProfile? hero = Heroes.GetValueOrDefault(heroId);
        if (hero is not null)
        {
            logger.LogWarning(
                "Development hero mock granted user {UserId} ownership of hero {HeroId}",
                externalUserId,
                heroId
            );
        }

        return Task.FromResult(hero);
    }
}
