using System.Diagnostics.Metrics;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Reward.Application.Observability;
using Reward.Presentation.Extensions;

namespace Reward.Test.Presentation.Extensions;

public sealed class TelemetryExtensionTests
{
    [Fact]
    public async Task ConfigureTelemetry_SdkDisabled_RegistersNothing()
    {
        await using WebApplication app = CreateBuilder("OTEL_SDK_DISABLED", "TRUE").Build();

        app.Services.GetService<MeterProvider>().Should().BeNull();
        app.Services.GetService<TracerProvider>().Should().BeNull();
    }

    [Fact]
    public async Task ConfigureTelemetry_WithCollector_RegistersMetricsAndTraces()
    {
        // Port 9 (discard) is never reached: nothing is recorded before the app is disposed.
        await using WebApplication app = CreateBuilder(
                "OTEL_EXPORTER_OTLP_ENDPOINT",
                "http://localhost:9"
            )
            .Build();

        app.Services.GetService<MeterProvider>().Should().NotBeNull();
        app.Services.GetService<TracerProvider>().Should().NotBeNull();
    }

    [Fact]
    public async Task ConfigureTelemetry_DurationHistograms_UseBucketsAroundTheLatencyTargets()
    {
        WebApplicationBuilder builder = CreateBuilder("OTEL_SDK_DISABLED", "false");
        var exporter = new BucketExporter();
        builder.Services.ConfigureOpenTelemetryMeterProvider(provider =>
            provider.AddReader(new BaseExportingMetricReader(exporter))
        );
        await using WebApplication app = builder.Build();
        MeterProvider provider = app.Services.GetRequiredService<MeterProvider>();
        using Meter meter = app
            .Services.GetRequiredService<IMeterFactory>()
            .Create(RewardMetrics.MeterName);

        meter.CreateHistogram<double>("test.duration", unit: "s").Record(0.15);
        meter.CreateHistogram<double>("test.size", unit: "By").Record(150);
        provider.ForceFlush();

        exporter
            .Bounds["test.duration"]
            .Should()
            .Equal(0.005, 0.01, 0.025, 0.05, 0.1, 0.2, 0.3, 0.5, 1, 2, 5);
        exporter.Bounds["test.size"].Should().NotEqual(exporter.Bounds["test.duration"]);
    }

    private static WebApplicationBuilder CreateBuilder(string key, string value)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Configuration[key] = value;
        return builder.ConfigureTelemetry();
    }

    /// <summary>Keeps the finite bucket bounds of every exported histogram.</summary>
    private sealed class BucketExporter : BaseExporter<Metric>
    {
        public Dictionary<string, List<double>> Bounds { get; } = [];

        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (Metric metric in batch)
            {
                if (metric.MetricType != MetricType.Histogram)
                {
                    continue;
                }

                foreach (ref readonly MetricPoint point in metric.GetMetricPoints())
                {
                    var bounds = new List<double>();
                    foreach (HistogramBucket bucket in point.GetHistogramBuckets())
                    {
                        if (double.IsFinite(bucket.ExplicitBound))
                        {
                            bounds.Add(bucket.ExplicitBound);
                        }
                    }

                    Bounds[metric.Name] = bounds;
                }
            }

            return ExportResult.Success;
        }
    }
}
