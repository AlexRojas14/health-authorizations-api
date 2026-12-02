using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.Domain.Authorizations;

/// <summary>
/// Authorized service with its cost split. The applied percentage is stored as a
/// snapshot: if the policy changes later, historical records are not altered.
/// </summary>
public sealed class AuthorizationDetail : Entity<long>
{
    private AuthorizationDetail()
    {
        Description = string.Empty;
    }

    internal AuthorizationDetail(int serviceTypeId, string description, CostSplit split)
    {
        ServiceTypeId = serviceTypeId;
        Description = Guard.Required(description, nameof(Description));
        ClaimedAmount = split.ClaimedAmount;
        InsurerPercentage = split.InsurerPercentage;
        InsurerAmount = split.InsurerAmount;
        AffiliateAmount = split.AffiliateAmount;
    }

    public long AuthorizationId { get; private set; }

    public int ServiceTypeId { get; private set; }

    public string Description { get; private set; }

    public Money ClaimedAmount { get; private set; }

    public Percentage InsurerPercentage { get; private set; }

    public Money InsurerAmount { get; private set; }

    public Money AffiliateAmount { get; private set; }
}
