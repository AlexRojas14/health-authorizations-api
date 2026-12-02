using HealthAuthorizations.Domain.Catalogs;

namespace HealthAuthorizations.Domain.Authorizations;

/// <summary>A service requested within an authorization.</summary>
public sealed record RequestedService(int ServiceTypeId, string Description, decimal ClaimedAmount);

/// <summary>
/// Input needed to create or update an authorization. It receives the already
/// loaded entities so the aggregate can validate their state and compatibility.
/// </summary>
public sealed record AuthorizationData(
    Affiliate Affiliate,
    Provider Provider,
    DateOnly AuthorizationDate,
    string? Diagnosis,
    string? Notes,
    IReadOnlyCollection<RequestedService> Services);
