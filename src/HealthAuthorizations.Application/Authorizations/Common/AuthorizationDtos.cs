using HealthAuthorizations.Domain.Authorizations;

namespace HealthAuthorizations.Application.Authorizations.Common;

/// <summary>Reference to a related entity with its display name.</summary>
public sealed record EntityReferenceDto(int Id, string Name);

/// <summary>Authorized service with its cost split.</summary>
public sealed record AuthorizationServiceDto
{
    public long Id { get; init; }

    public int ServiceTypeId { get; init; }

    public string ServiceTypeName { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public decimal ClaimedAmount { get; init; }

    public decimal InsurerPercentage { get; init; }

    public decimal InsurerAmount { get; init; }

    public decimal AffiliateAmount { get; init; }
}

/// <summary>Full authorization, including the version used for optimistic concurrency.</summary>
public sealed record AuthorizationDetailDto
{
    public long Id { get; init; }

    public string Number { get; init; } = string.Empty;

    public AuthorizationStatus Status { get; init; }

    public DateOnly AuthorizationDate { get; init; }

    public EntityReferenceDto Affiliate { get; init; } = null!;

    public EntityReferenceDto Provider { get; init; } = null!;

    public EntityReferenceDto Policyholder { get; init; } = null!;

    public EntityReferenceDto? Intermediary { get; init; }

    public string? Diagnosis { get; init; }

    public string? Notes { get; init; }

    public decimal TotalClaimedAmount { get; init; }

    public decimal TotalInsurerAmount { get; init; }

    public decimal TotalAffiliateAmount { get; init; }

    public string? DeactivationReason { get; init; }

    public DateTimeOffset? DeactivatedAt { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? ModifiedAt { get; init; }

    public string? ModifiedBy { get; init; }

    public IReadOnlyList<AuthorizationServiceDto> Services { get; init; } = [];

    /// <summary>Opaque version; send it back in <c>If-Match</c> to modify the authorization.</summary>
    public string Version { get; init; } = string.Empty;
}

/// <summary>Row of the authorization listing.</summary>
public sealed record AuthorizationSummaryDto
{
    public long Id { get; init; }

    public string Number { get; init; } = string.Empty;

    public AuthorizationStatus Status { get; init; }

    public DateOnly AuthorizationDate { get; init; }

    public int AffiliateId { get; init; }

    public string AffiliateName { get; init; } = string.Empty;

    public int ProviderId { get; init; }

    public string ProviderName { get; init; } = string.Empty;

    public int PolicyholderId { get; init; }

    public string PolicyholderName { get; init; } = string.Empty;

    public decimal TotalClaimedAmount { get; init; }

    public decimal TotalInsurerAmount { get; init; }

    public decimal TotalAffiliateAmount { get; init; }
}
