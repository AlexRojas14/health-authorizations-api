using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace HealthAuthorizations.Infrastructure.Diagnostics;

/// <summary>Names of the custom traces and metrics, registered by the API in OpenTelemetry.</summary>
public static class HealthAuthorizationsTelemetry
{
    public const string ServiceName = "health-authorizations-api";

    /// <summary>Activity source and meter of this service.</summary>
    public const string SourceName = "HealthAuthorizations";

    /// <summary>
    /// Tag of the outbox polling query. It runs every few seconds even when there is nothing to
    /// publish, so the API leaves it out of the traces instead of filling them with empty polls.
    /// </summary>
    public const string OutboxPollingTag = "outbox-polling";

    internal static readonly ActivitySource ActivitySource = new(SourceName);
}

/// <summary>Business and outbox metrics (OpenTelemetry semantic naming).</summary>
internal sealed class OutboxMetrics
{
    private readonly Counter<long> _recorded;
    private readonly Counter<long> _published;
    private readonly Counter<long> _failed;
    private readonly Histogram<double> _lag;

    public OutboxMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(HealthAuthorizationsTelemetry.SourceName);
        _recorded = meter.CreateCounter<long>(
            "health_authorizations.events.recorded",
            unit: "{event}",
            description: "Domain events stored in the outbox, by type (created, updated, status changed).");
        _published = meter.CreateCounter<long>(
            "health_authorizations.outbox.published",
            unit: "{message}",
            description: "Outbox messages confirmed by the broker.");
        _failed = meter.CreateCounter<long>(
            "health_authorizations.outbox.publish_failures",
            unit: "{message}",
            description: "Failed publish attempts; the message is retried later.");
        _lag = meter.CreateHistogram<double>(
            "health_authorizations.outbox.publish_lag",
            unit: "s",
            description: "Time from the change until its event was confirmed by the broker.");
    }

    public void Recorded(string routingKey) => _recorded.Add(1, Tag(routingKey));

    public void Published(string routingKey, TimeSpan lag)
    {
        _published.Add(1, Tag(routingKey));
        _lag.Record(Math.Max(lag.TotalSeconds, 0), Tag(routingKey));
    }

    public void Failed(string routingKey) => _failed.Add(1, Tag(routingKey));

    private static KeyValuePair<string, object?> Tag(string routingKey) => new("event.type", routingKey);
}
