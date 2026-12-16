namespace Reward.Application.Ports;

/// <summary>Who sent the current request.</summary>
public interface ICallerContext
{
    /// <summary>
    /// True for a player request coming through the API Gateway (public HTTP API). False for
    /// internal service-to-service gRPC calls (Combat, Dungeon), which are trusted and act on
    /// behalf of a game, not of a player.
    /// </summary>
    bool IsPlayerRequest { get; }

    /// <summary>Trusted identity set by the API Gateway (X-User-Id), or null when absent.</summary>
    string? ExternalUserId { get; }
}
