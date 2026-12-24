namespace Reward.Application.Ports;

/// <summary>
/// Asks Player, which owns heroes, for a hero that belongs to a given user, with the data
/// required to validate equipment eligibility.
/// </summary>
public interface IHeroProfileClient
{
    /// <param name="externalUserId">Trusted gateway identity (X-User-Id, Keycloak subject).</param>
    /// <returns>
    /// The hero profile, or <c>null</c> when the hero does not exist or does not belong to
    /// the user. Both cases are answered the same way so the existence of another player's
    /// hero is never disclosed.
    /// </returns>
    /// <exception cref="Reward.Application.Exceptions.ExternalServiceUnavailableException">
    /// Player cannot answer: no ownership can be assumed.
    /// </exception>
    Task<HeroProfile?> GetOwnedHeroAsync(
        string externalUserId,
        Guid heroId,
        CancellationToken cancellationToken
    );
}

public sealed record HeroProfile(
    Guid HeroId,
    int Level,
    IReadOnlySet<string> ClassTags,
    Guid? PlayerId = null
);
