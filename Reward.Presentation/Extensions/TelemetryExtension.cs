using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Reward.Application.Observability;

namespace Reward.Presentation.Extensions;

/// <summary>
/// OpenTelemetry metrics and traces (ADR-GLOB-009). Configured only through the standard
/// OTEL_* variables already provided by the Lantern stack, so this code holds no endpoint:
/// <list type="bullet">
/// <item><c>OTEL_SDK_DISABLED=true</c>: nothing is registered (the local stack default).</item>
/// <item><c>OTEL_EXPORTER_OTLP_ENDPOINT</c>: OTLP export to the collector; without it the
/// meters still exist and can be read locally with <c>dotnet-counters</c>.</item>
/// <item><c>OTEL_SERVICE_NAME</c>: resource name (defaults to "rewards").</item>
/// </list>
/// </summary>
public static class TelemetryExtension
{
    public static WebApplicationBuilder ConfigureTelemetry(this WebApplicationBuilder builder)
    {
        ConfigurationManager configuration = builder.Configuration;
        if (
            string.Equals(
                configuration["OTEL_SDK_DISABLED"],
                "true",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return builder;
        }

        bool exportOtlp = !string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
        string serviceName = configuration["OTEL_SERVICE_NAME"] ?? "rewards";

        builder
            .Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithMetrics(metrics =>
            {
                metrics
                    // Business and technical KPIs (docs/kpi-reward.md).
                    .AddMeter(RewardMetrics.MeterName)
                    // http.server.request.duration: latency and error rate per route.
                    .AddAspNetCoreInstrumentation()
                    .AddRuntimeInstrumentation()
                    // Latency KPIs are judged on p95/p99 against 200 ms and 500 ms targets: every
                    // duration histogram in seconds gets buckets dense around those targets.
                    .AddView(instrument =>
                        instrument.Unit == "s"
                        && instrument
                            .GetType()
                            .Name.StartsWith("Histogram", StringComparison.Ordinal)
                            ? new ExplicitBucketHistogramConfiguration
                            {
                                Boundaries =
                                [
                                    0.005,
                                    0.01,
                                    0.025,
                                    0.05,
                                    0.1,
                                    0.2,
                                    0.3,
                                    0.5,
                                    1,
                                    2,
                                    5,
                                ],
                            }
                            : null
                    );
                if (exportOtlp)
                {
                    metrics.AddOtlpExporter();
                }
            })
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation(options =>
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health")
                );
                if (exportOtlp)
                {
                    tracing.AddOtlpExporter();
                }
            });

        return builder;
    }
}
