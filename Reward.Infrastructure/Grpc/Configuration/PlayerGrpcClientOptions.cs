namespace Reward.Infrastructure.Grpc.Configuration;

public sealed class PlayerGrpcClientOptions
{
    public const string SectionName = "Grpc:Player";

    /// <summary>Internal gRPC endpoint of the Player service. Defaults to localhost for development.</summary>
    public string Address { get; init; } = "http://localhost:8081";

    public int TimeoutSeconds { get; init; } = 2;

    /// <summary>
    /// Explicit opt-in for isolated local development without Player. Bypasses
    /// ownership and participation checks and must remain off for multiplayer.
    /// </summary>
    public bool UseDevelopmentMock { get; init; }
}
