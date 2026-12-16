using Reward.Application.Ports;

namespace Reward.Presentation.Authentication;

/// <summary>
/// Identifies the caller of the current HTTP request. The API Gateway authenticates the
/// Keycloak token and forwards the subject as X-User-Id (ADR-GLOB-004); Reward trusts that
/// header only because the public HTTP API is reachable through the gateway alone.
/// Only an endpoint mapped by the gRPC server is an internal service call.
/// </summary>
public sealed class HttpCallerContext(IHttpContextAccessor accessor) : ICallerContext
{
    public const string UserIdHeader = "X-User-Id";

    public bool IsPlayerRequest
    {
        get
        {
            HttpContext? context = accessor.HttpContext;
            return context is not null
                && context
                    .GetEndpoint()
                    ?.Metadata.GetMetadata<global::Grpc.AspNetCore.Server.GrpcMethodMetadata>()
                    is null;
        }
    }

    public string? ExternalUserId
    {
        get
        {
            string? value = accessor.HttpContext?.Request.Headers[UserIdHeader].ToString();
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
