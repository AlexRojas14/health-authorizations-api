using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.Authorizations;

/// <summary>A new authorization was registered.</summary>
public sealed record AuthorizationCreated(
    long AuthorizationId,
    string Number,
    int AffiliateId,
    int ProviderId,
    int PolicyholderId,
    decimal TotalClaimedAmount,
    decimal TotalInsurerAmount,
    decimal TotalAffiliateAmount,
    DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

/// <summary>The data or services of an authorization were modified.</summary>
public sealed record AuthorizationUpdated(
    long AuthorizationId,
    string Number,
    decimal TotalClaimedAmount,
    decimal TotalInsurerAmount,
    decimal TotalAffiliateAmount,
    DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

/// <summary>The status of an authorization changed (for example, it was deactivated).</summary>
public sealed record AuthorizationStatusChanged(
    long AuthorizationId,
    string Number,
    AuthorizationStatus PreviousStatus,
    AuthorizationStatus NewStatus,
    string Reason,
    DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);
