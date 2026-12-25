using Reward.Application.Ports;

namespace Reward.Test.Integration;

/// <summary>
/// Stand-in for Player in integration tests: <see cref="OwnerUserId"/> owns every hero, any
/// other user owns none. The seeded warrior keeps the profile the equipment tests rely on.
/// </summary>
public sealed class IntegrationHeroProfileClient : IHeroProfileClient
{
    public const string OwnerUserId = "integration-test-player";
    public const string OtherUserId = "integration-test-intruder";
    public static readonly Guid WarriorPlayerId = Guid.NewGuid();

    private static readonly Guid WarriorHeroId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Task<HeroProfile?> GetOwnedHeroAsync(
        string externalUserId,
        Guid heroId,
        CancellationToken cancellationToken
    )
    {
        if (externalUserId != OwnerUserId)
        {
            return Task.FromResult<HeroProfile?>(null);
        }

        HeroProfile hero =
            heroId == WarriorHeroId
                ? new HeroProfile(
                    heroId,
                    3,
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "WARRIOR" },
                    WarriorPlayerId
                )
                : new HeroProfile(heroId, 1, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        return Task.FromResult<HeroProfile?>(hero);
    }
}
