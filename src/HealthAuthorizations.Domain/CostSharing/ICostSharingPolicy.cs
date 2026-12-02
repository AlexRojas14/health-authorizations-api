using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.Domain.CostSharing;

/// <summary>
/// Strategy that splits a claimed amount between the insurer (ARS) and the affiliate.
/// New rules (caps, deductibles, fixed copays) are added as new implementations
/// without changing the <c>Authorization</c> aggregate.
/// </summary>
public interface ICostSharingPolicy
{
    CostSplit Split(Money claimedAmount);
}

/// <summary>Result of applying a policy to a claimed amount.</summary>
public sealed record CostSplit(
    Money ClaimedAmount,
    Percentage InsurerPercentage,
    Money InsurerAmount,
    Money AffiliateAmount);

/// <summary>Finds the policy that applies to a service type on a given date.</summary>
public interface ICostSharingPolicyResolver
{
    ICostSharingPolicy Resolve(int serviceTypeId, DateOnly date);
}
