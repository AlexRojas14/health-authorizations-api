using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Application.IntegrationEvents;

/// <summary>
/// Message published to other systems. The envelope is stable; <see cref="Data"/> follows the
/// contract identified by <see cref="Type"/> and <see cref="Version"/>. Breaking changes publish a
/// new version (for example <c>authorization.created.v2</c>) alongside the old one, so consumers
/// migrate at their own pace.
/// </summary>
/// <param name="Id">Unique message id: consumers use it to ignore duplicates (delivery is at least once).</param>
/// <param name="Type">Event name, for example <c>authorization.created</c>.</param>
/// <param name="Version">Contract version of <see cref="Data"/>.</param>
/// <param name="OccurredAt">When it happened in the domain.</param>
/// <param name="Source">Publishing system.</param>
/// <param name="CorrelationId">Correlation id of the request that caused it.</param>
/// <param name="Data">Event payload.</param>
public sealed record IntegrationEventEnvelope(
    Guid Id,
    string Type,
    int Version,
    DateTimeOffset OccurredAt,
    string Source,
    string? CorrelationId,
    object Data)
{
    public const string SourceName = "health-authorizations-api";

    /// <summary>RabbitMQ routing key: <c>{type}.v{version}</c>.</summary>
    public string RoutingKey => $"{Type}.v{Version}";
}

/// <summary>Version 1 of <c>authorization.created</c>.</summary>
public sealed record AuthorizationCreatedV1(
    long AuthorizationId,
    string Number,
    int AffiliateId,
    int ProviderId,
    int PolicyholderId,
    decimal TotalClaimedAmount,
    decimal TotalInsurerAmount,
    decimal TotalAffiliateAmount);

/// <summary>Version 1 of <c>authorization.updated</c>.</summary>
public sealed record AuthorizationUpdatedV1(
    long AuthorizationId,
    string Number,
    decimal TotalClaimedAmount,
    decimal TotalInsurerAmount,
    decimal TotalAffiliateAmount);

/// <summary>Version 1 of <c>authorization.status-changed</c>.</summary>
public sealed record AuthorizationStatusChangedV1(
    long AuthorizationId,
    string Number,
    string PreviousStatus,
    string NewStatus,
    string Reason);

/// <summary>
/// Translates domain events into public contracts. Keeping them separate means the
/// domain can evolve without breaking the systems that consume the events.
/// </summary>
public static class IntegrationEventMapper
{
    public static IntegrationEventEnvelope? Map(IDomainEvent domainEvent, string? correlationId) =>
        domainEvent switch
        {
            AuthorizationCreated e => Envelope(e, "authorization.created", correlationId, new AuthorizationCreatedV1(
                e.AuthorizationId,
                e.Number,
                e.AffiliateId,
                e.ProviderId,
                e.PolicyholderId,
                e.TotalClaimedAmount,
                e.TotalInsurerAmount,
                e.TotalAffiliateAmount)),
            AuthorizationUpdated e => Envelope(e, "authorization.updated", correlationId, new AuthorizationUpdatedV1(
                e.AuthorizationId,
                e.Number,
                e.TotalClaimedAmount,
                e.TotalInsurerAmount,
                e.TotalAffiliateAmount)),
            AuthorizationStatusChanged e => Envelope(e, "authorization.status-changed", correlationId, new AuthorizationStatusChangedV1(
                e.AuthorizationId,
                e.Number,
                e.PreviousStatus.ToString(),
                e.NewStatus.ToString(),
                e.Reason)),
            _ => null,
        };

    private static IntegrationEventEnvelope Envelope(IDomainEvent e, string type, string? correlationId, object data) =>
        new(e.EventId, type, 1, e.OccurredAt, IntegrationEventEnvelope.SourceName, correlationId, data);
}
