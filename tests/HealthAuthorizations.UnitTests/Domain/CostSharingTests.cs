using System.Globalization;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.UnitTests.Domain;

public class CostSharingPolicyTests
{
    [Fact]
    public void Split_GeneralPolicy_Gives70ToInsurerAnd30ToAffiliate()
    {
        var split = TestData.GeneralPolicy().Split(Money.Create(1000m));

        split.InsurerAmount.Value.ShouldBe(700m);
        split.AffiliateAmount.Value.ShouldBe(300m);
        split.InsurerPercentage.Value.ShouldBe(70m);
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.05)]
    [InlineData(333.33)]
    [InlineData(999_999.99)]
    public void Split_AlwaysAddsUpToTheClaimedAmount(double claimed)
    {
        var amount = Money.Create((decimal)claimed);

        var split = TestData.GeneralPolicy().Split(amount);

        (split.InsurerAmount + split.AffiliateAmount).ShouldBe(amount);
    }

    [Fact]
    public void Create_WithEndBeforeStart_ThrowsDomainException()
    {
        var ex = Should.Throw<DomainException>(() =>
            new CostSharingPolicy(1, Percentage.Create(70m), new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 9)));

        ex.Code.ShouldBe(ErrorCodes.InvalidValidityPeriod);
    }

    [Theory]
    [InlineData(1, "2026-01-01", true)]
    [InlineData(1, "2026-12-31", true)]
    [InlineData(1, "2025-12-31", false)]
    [InlineData(1, "2027-01-01", false)]
    [InlineData(2, "2026-06-01", false)]
    public void AppliesTo_ConsidersServiceTypeAndValidity(int serviceTypeId, string date, bool expected)
    {
        var policy = new CostSharingPolicy(
            1, Percentage.Create(80m), new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), serviceTypeId: 1);

        policy.AppliesTo(serviceTypeId, DateOnly.Parse(date, CultureInfo.InvariantCulture)).ShouldBe(expected);
        policy.AffiliatePercentage.Value.ShouldBe(20m);
        policy.IsServiceSpecific.ShouldBeTrue();
    }
}

public class CostSharingPolicyResolverTests
{
    private static readonly DateOnly Date = new(2026, 6, 15);

    [Fact]
    public void Resolve_PrefersServiceSpecificPolicyOverGeneral()
    {
        var emergencies = new CostSharingPolicy(2, Percentage.Create(90m), new DateOnly(2026, 1, 1), serviceTypeId: 2);
        var resolver = TestData.Resolver(emergencies);

        resolver.Resolve(2, Date).ShouldBeSameAs(emergencies);
        resolver.Resolve(1, Date).ShouldNotBeSameAs(emergencies);
    }

    [Fact]
    public void Resolve_AmongGeneralPolicies_UsesMostRecentStartDate()
    {
        var newer = new CostSharingPolicy(2, Percentage.Create(75m), new DateOnly(2026, 6, 1));
        var resolver = TestData.Resolver(newer);

        resolver.Resolve(1, Date).ShouldBeSameAs(newer);
        resolver.Resolve(1, new DateOnly(2026, 5, 31)).ShouldNotBeSameAs(newer);
    }

    [Fact]
    public void Resolve_WithoutPolicyInForce_ThrowsDomainException()
    {
        var expired = new CostSharingPolicy(1, Percentage.Create(70m), new DateOnly(2020, 1, 1), new DateOnly(2020, 12, 31));
        var resolver = new CostSharingPolicyResolver([expired]);

        var ex = Should.Throw<DomainException>(() => resolver.Resolve(1, Date));

        ex.Code.ShouldBe(ErrorCodes.NoCostSharingPolicy);
    }
}
