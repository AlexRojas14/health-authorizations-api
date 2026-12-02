using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.Domain.CostSharing;

/// <summary>
/// Configurable percentage policy (70 % insurer / 30 % affiliate by default).
/// Stored in the database with a validity period and, optionally, a specific
/// service type, so changing the rule does not require a code deployment.
/// </summary>
public sealed class CostSharingPolicy : Entity<int>, ICostSharingPolicy
{
    private CostSharingPolicy()
    {
    }

    public CostSharingPolicy(
        int id,
        Percentage insurerPercentage,
        DateOnly validFrom,
        DateOnly? validTo = null,
        int? serviceTypeId = null)
        : base(id)
    {
        if (validTo < validFrom)
        {
            throw new DomainException(
                ErrorCodes.InvalidValidityPeriod,
                "La fecha de fin de vigencia no puede ser anterior a la de inicio.");
        }

        InsurerPercentage = insurerPercentage;
        ValidFrom = validFrom;
        ValidTo = validTo;
        ServiceTypeId = serviceTypeId;
    }

    /// <summary>Service type the policy applies to; <c>null</c> means it is the general policy.</summary>
    public int? ServiceTypeId { get; private set; }

    public Percentage InsurerPercentage { get; private set; }

    public Percentage AffiliatePercentage => InsurerPercentage.Complement;

    public DateOnly ValidFrom { get; private set; }

    public DateOnly? ValidTo { get; private set; }

    public bool IsServiceSpecific => ServiceTypeId.HasValue;

    public bool AppliesTo(int serviceTypeId, DateOnly date) =>
        (ServiceTypeId is null || ServiceTypeId == serviceTypeId)
        && date >= ValidFrom
        && (ValidTo is null || date <= ValidTo);

    /// <summary>
    /// The insurer covers the rounded percentage and the affiliate pays the
    /// remainder, so both always add up to the claimed amount (no lost cents).
    /// </summary>
    public CostSplit Split(Money claimedAmount)
    {
        var insurerAmount = claimedAmount.ApplyPercentage(InsurerPercentage);
        return new CostSplit(claimedAmount, InsurerPercentage, insurerAmount, claimedAmount - insurerAmount);
    }
}
