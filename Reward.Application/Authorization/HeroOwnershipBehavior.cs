using MediatR;
using Reward.Application.Observability;
using Reward.Application.Ports;
using Reward.Domain.Exceptions;

namespace Reward.Application.Authorization;

/// <summary>
/// Object-level authorization for hero data (prevents IDOR): a player may only read or change
/// the inventory and chests of a hero they own. Runs before the handler: a refused request
/// writes nothing.
/// <list type="bullet">
/// <item>No trusted identity on a player request: 401.</item>
/// <item>Unknown hero or hero of another player: 404, the same answer for both, so the
/// existence of another player's hero is not disclosed.</item>
/// <item>Player unavailable: 503, access is never granted by default.</item>
/// </list>
/// Internal gRPC calls from trusted services are not player requests and are not checked here.
/// </summary>
public sealed class HeroOwnershipBehavior<TRequest, TResponse>(
    ICallerContext caller,
    IHeroProfileClient heroProfiles,
    HeroAccessContext heroAccess,
    RewardMetrics metrics
) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(next);

        if (request is not IHeroOwnedRequest heroRequest || !caller.IsPlayerRequest)
        {
            return await next(cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(caller.ExternalUserId))
        {
            metrics.RecordHeroAccessDenied(MetricValues.DeniedReason.MissingIdentity);
            throw new UnauthorizedException("The authenticated user identity is missing.");
        }

        HeroProfile? hero = await heroProfiles.GetOwnedHeroAsync(
            caller.ExternalUserId,
            heroRequest.HeroId,
            cancellationToken
        );
        if (hero is null)
        {
            // KPI: a spike means someone is probing other players' heroes (IDOR attempts).
            metrics.RecordHeroAccessDenied(MetricValues.DeniedReason.NotOwner);
            throw new KeyNotFoundException($"Hero '{heroRequest.HeroId}' was not found.");
        }

        heroAccess.VerifiedHero = hero;
        return await next(cancellationToken);
    }
}
