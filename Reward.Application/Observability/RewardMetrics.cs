using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Reward.Application.Observability;

/// <summary>
/// Reward's KPIs as OpenTelemetry-compatible instruments (System.Diagnostics.Metrics, ADR-GLOB-009).
/// The definitions, targets and formulas of each KPI are in docs/kpi-reward.md.
/// Instrument names follow OpenTelemetry conventions (dot-separated, unit suffix in the unit).
/// </summary>
public sealed class RewardMetrics
{
    public const string MeterName = "Reward";

    private readonly Counter<long> _inventoryActions;
    private readonly Histogram<double> _inventoryActionDuration;
    private readonly Counter<long> _heroAccessDenied;
    private readonly Histogram<double> _playerCallDuration;
    private readonly Counter<long> _outboxPublished;
    private readonly Counter<long> _outboxPublishFailures;

    private long _outboxPending;
    private double _outboxOldestPendingAgeSeconds;

    public RewardMetrics(IMeterFactory meterFactory)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        Meter meter = meterFactory.Create(MeterName);

        _inventoryActions = meter.CreateCounter<long>(
            "reward.inventory.actions",
            unit: "{action}",
            description: "Player inventory actions by action and outcome (success, refusal, error)."
        );
        _inventoryActionDuration = meter.CreateHistogram<double>(
            "reward.inventory.action.duration",
            unit: "s",
            description: "Duration of an inventory action, including its database transaction."
        );
        _heroAccessDenied = meter.CreateCounter<long>(
            "reward.security.hero_access.denied",
            unit: "{request}",
            description: "Player requests refused by the hero ownership check (possible IDOR attempts)."
        );
        _playerCallDuration = meter.CreateHistogram<double>(
            "reward.player.call.duration",
            unit: "s",
            description: "Duration of synchronous calls to the Player service, by outcome."
        );
        _outboxPublished = meter.CreateCounter<long>(
            "reward.outbox.published",
            unit: "{message}",
            description: "Integration events confirmed by the broker, by event type."
        );
        _outboxPublishFailures = meter.CreateCounter<long>(
            "reward.outbox.publish.failures",
            unit: "{attempt}",
            description: "Failed publication attempts (the message stays pending and is retried)."
        );
        meter.CreateObservableGauge(
            "reward.outbox.pending",
            () => Volatile.Read(ref _outboxPending),
            unit: "{message}",
            description: "Committed integration events not yet published."
        );
        meter.CreateObservableGauge(
            "reward.outbox.oldest_pending.age",
            () => Volatile.Read(ref _outboxOldestPendingAgeSeconds),
            unit: "s",
            description: "Age of the oldest unpublished event: how late consumers are."
        );
    }

    public void RecordInventoryAction(string action, string outcome, TimeSpan duration)
    {
        var tags = new TagList { { "action", action }, { "outcome", outcome } };
        _inventoryActions.Add(1, tags);
        _inventoryActionDuration.Record(duration.TotalSeconds, tags);
    }

    public void RecordHeroAccessDenied(string reason) =>
        _heroAccessDenied.Add(1, new KeyValuePair<string, object?>("reason", reason));

    public void RecordPlayerCall(string operation, string outcome, TimeSpan duration) =>
        _playerCallDuration.Record(
            duration.TotalSeconds,
            new KeyValuePair<string, object?>("operation", operation),
            new KeyValuePair<string, object?>("outcome", outcome)
        );

    public void RecordOutboxPublished(string eventType) =>
        _outboxPublished.Add(1, new KeyValuePair<string, object?>("event.type", eventType));

    public void RecordOutboxPublishFailure(string eventType) =>
        _outboxPublishFailures.Add(1, new KeyValuePair<string, object?>("event.type", eventType));

    public void UpdateOutboxBacklog(long pending, TimeSpan oldestPendingAge)
    {
        Volatile.Write(ref _outboxPending, pending);
        Volatile.Write(ref _outboxOldestPendingAgeSeconds, oldestPendingAge.TotalSeconds);
    }
}

/// <summary>Stable tag values, so dashboards and alerts never depend on free text.</summary>
public static class MetricValues
{
    public static class Outcome
    {
        public const string Success = "success";
        public const string Replayed = "replayed";
        public const string RefusedCapacity = "refused_capacity";
        public const string RefusedRule = "refused_rule";
        public const string NotFound = "not_found";
        public const string Unauthorized = "unauthorized";
        public const string DependencyUnavailable = "dependency_unavailable";
        public const string Error = "error";
    }

    public static class DeniedReason
    {
        public const string MissingIdentity = "missing_identity";
        public const string NotOwner = "not_owner";
    }
}
