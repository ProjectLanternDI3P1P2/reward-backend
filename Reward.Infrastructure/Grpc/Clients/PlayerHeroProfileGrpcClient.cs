using System.Diagnostics;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Reward.Application.Exceptions;
using Reward.Application.Observability;
using Reward.Application.Ports;
using Reward.Contracts.V1;
using Reward.Infrastructure.Grpc.Configuration;

namespace Reward.Infrastructure.Grpc.Clients;

/// <summary>gRPC implementation of the hero profile port, served by the Player service.</summary>
public sealed class PlayerHeroProfileGrpcClient(
    RewardPlayerService.RewardPlayerServiceClient client,
    IOptions<PlayerGrpcClientOptions> options,
    RewardMetrics metrics
) : IHeroProfileClient
{
    public async Task<HeroProfile?> GetOwnedHeroAsync(
        string externalUserId,
        Guid heroId,
        CancellationToken cancellationToken
    )
    {
        long started = Stopwatch.GetTimestamp();
        string outcome = MetricValues.Outcome.Error;
        try
        {
            GetOwnedHeroReply reply = await client.GetOwnedHeroAsync(
                new GetOwnedHeroRequest
                {
                    ExternalUserId = externalUserId,
                    HeroId = heroId.ToString(),
                },
                new CallOptions(
                    deadline: DateTime.UtcNow.AddSeconds(options.Value.TimeoutSeconds),
                    cancellationToken: cancellationToken
                )
            );

            outcome = reply.IsOwner ? MetricValues.Outcome.Success : MetricValues.Outcome.NotFound;
            return reply.IsOwner
                ? new HeroProfile(
                    heroId,
                    reply.Level,
                    new HashSet<string>(reply.ClassTags, StringComparer.OrdinalIgnoreCase),
                    Guid.TryParse(reply.PlayerId, out var owner) && owner != Guid.Empty
                        ? owner
                        : null
                )
                : null;
        }
        // Without Player's answer nothing proves the caller owns the hero: the access is
        // refused as unavailable, never granted by default.
        catch (RpcException exception) when (exception.StatusCode != StatusCode.Cancelled)
        {
            outcome = MetricValues.Outcome.DependencyUnavailable;
            throw new ExternalServiceUnavailableException("Player", exception);
        }
        finally
        {
            // KPI: Player latency and availability as seen by Reward.
            metrics.RecordPlayerCall("get_owned_hero", outcome, Stopwatch.GetElapsedTime(started));
        }
    }
}
