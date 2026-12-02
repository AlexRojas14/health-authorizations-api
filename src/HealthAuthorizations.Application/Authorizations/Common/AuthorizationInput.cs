namespace HealthAuthorizations.Application.Authorizations.Common;

/// <summary>A service requested by the client.</summary>
public sealed record AuthorizationServiceInput(int ServiceTypeId, string Description, decimal ClaimedAmount);

/// <summary>Data shared by the create and update commands.</summary>
public interface IAuthorizationInput
{
    int AffiliateId { get; }

    int ProviderId { get; }

    DateOnly AuthorizationDate { get; }

    string? Diagnosis { get; }

    string? Notes { get; }

    IReadOnlyList<AuthorizationServiceInput> Services { get; }
}
