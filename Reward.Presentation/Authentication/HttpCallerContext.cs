using Reward.Application.Ports;

namespace Reward.Presentation.Authentication;

/// <summary>
/// Identifies the caller of the current HTTP request. The API Gateway authenticates the
/// Keycloak token and forwards the subject as X-User-Id (ADR-GLOB-004); Reward trusts that
/// header only because the public HTTP API is reachable through the gateway alone.
/// gRPC calls (application/grpc, internal port) come from trusted services, not players.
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
                && context.Request.ContentType?.StartsWith(
                    "application/grpc",
                    StringComparison.OrdinalIgnoreCase
                ) != true;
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
