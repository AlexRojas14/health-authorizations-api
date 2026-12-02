using System.Globalization;
using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.CostSharing;

/// <summary>
/// Picks the most precise policy in force: a service-specific policy wins over
/// the general one and, among equals, the one with the most recent start date wins.
/// </summary>
public sealed class CostSharingPolicyResolver : ICostSharingPolicyResolver
{
    private readonly IReadOnlyList<CostSharingPolicy> _policies;

    public CostSharingPolicyResolver(IEnumerable<CostSharingPolicy> policies)
    {
        _policies = [.. policies];
    }

    public ICostSharingPolicy Resolve(int serviceTypeId, DateOnly date) =>
        _policies
            .Where(p => p.AppliesTo(serviceTypeId, date))
            .OrderByDescending(p => p.IsServiceSpecific)
            .ThenByDescending(p => p.ValidFrom)
            .FirstOrDefault()
        ?? throw new DomainException(
            ErrorCodes.NoCostSharingPolicy,
            string.Create(
                CultureInfo.InvariantCulture,
                $"No existe una política de distribución vigente para el tipo de servicio {serviceTypeId} en la fecha {date:yyyy-MM-dd}."));
}
