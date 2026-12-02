using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Authorizations.List;
using HealthAuthorizations.Application.Catalogs;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.IntegrationTests.Persistence;

namespace HealthAuthorizations.IntegrationTests.UseCases;

public class QueryTests(SqlServerFixture fixture) : UseCaseTestBase(fixture)
{
    private const int ListingAffiliateId = 11;

    [Fact]
    public async Task List_WalksEveryPageInOrderWithoutDuplicates()
    {
        for (var i = 0; i < 5; i++)
        {
            await CreateAsync(NewCommand(ListingAffiliateId) with { AuthorizationDate = Yesterday.AddDays(-(i % 3)) });
        }

        var seen = new List<AuthorizationSummaryDto>();
        string? cursor = null;
        do
        {
            var page = await SendAsync(new ListAuthorizationsQuery
            {
                AffiliateId = ListingAffiliateId,
                PageSize = 2,
                Cursor = cursor,
            });
            page.Items.Count.ShouldBeLessThanOrEqualTo(2);
            seen.AddRange(page.Items);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        seen.Count.ShouldBeGreaterThanOrEqualTo(5);
        seen.Select(a => a.Id).ShouldBeUnique();
        seen.ShouldAllBe(a => a.AffiliateId == ListingAffiliateId);
        seen.Select(a => (a.AuthorizationDate, a.Id))
            .ShouldBe(seen.Select(a => (a.AuthorizationDate, a.Id)).OrderByDescending(k => k.AuthorizationDate).ThenByDescending(k => k.Id));
        seen[0].AffiliateName.ShouldNotBeNullOrWhiteSpace();
        seen[0].ProviderName.ShouldNotBeNullOrWhiteSpace();
        seen[0].TotalInsurerAmount.ShouldBe(700m);
    }

    [Fact]
    public async Task List_FiltersByNumberStatusAndDates()
    {
        var created = await CreateAsync();

        var byNumber = await SendAsync(new ListAuthorizationsQuery { Number = created.Number.ToLowerInvariant() });
        byNumber.Items.ShouldHaveSingleItem().Id.ShouldBe(created.Id);
        byNumber.HasMore.ShouldBeFalse();

        var filtered = await SendAsync(new ListAuthorizationsQuery
        {
            Status = AuthorizationStatus.Active,
            ProviderId = ClinicProviderId,
            PolicyholderId = created.Policyholder.Id,
            IntermediaryId = created.Intermediary?.Id,
            DateFrom = Yesterday,
            DateTo = Yesterday,
            PageSize = 100,
        });
        filtered.Items.ShouldContain(a => a.Id == created.Id);
        filtered.Items.ShouldAllBe(a => a.Status == AuthorizationStatus.Active && a.AuthorizationDate == Yesterday);

        var outOfRange = await SendAsync(new ListAuthorizationsQuery { Number = created.Number, DateTo = Yesterday.AddDays(-1) });
        outOfRange.Items.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(CatalogType.ServiceTypes, 6)]
    [InlineData(CatalogType.ProviderTypes, 4)]
    [InlineData(CatalogType.Intermediaries, 3)]
    [InlineData(CatalogType.Policyholders, 5)]
    public async Task Catalogs_ReturnTheSeededItems(CatalogType type, int expected)
    {
        var items = await SendAsync(new GetCatalogQuery(type, OnlyActive: true));

        items.Count.ShouldBe(expected);
        items.Select(i => i.Name).ShouldBe(items.Select(i => i.Name).Order(StringComparer.CurrentCulture));
    }

    [Fact]
    public async Task Providers_CanBeFilteredByTypeAndStatus()
    {
        var all = await SendAsync(new GetProvidersQuery());
        var activeClinics = await SendAsync(new GetProvidersQuery(ProviderTypeId: 3, OnlyActive: true));

        all.Count.ShouldBe(10);
        activeClinics.ShouldNotBeEmpty();
        activeClinics.ShouldAllBe(p => p.ProviderTypeId == 3 && p.IsActive && p.ProviderTypeName != string.Empty);
    }

    [Fact]
    public async Task Affiliates_AreSearchedAndPaginated()
    {
        var firstPage = await SendAsync(new SearchAffiliatesQuery { PageSize = 5 });
        var active = await SendAsync(new SearchAffiliatesQuery { OnlyActive = true, PageSize = 100 });
        var byPolicyholder = await SendAsync(new SearchAffiliatesQuery { PolicyholderId = 1 });

        firstPage.TotalCount.ShouldBe(20);
        firstPage.Items.Count.ShouldBe(5);
        firstPage.TotalPages.ShouldBe(4);
        active.TotalCount.ShouldBe(19);
        byPolicyholder.Items.ShouldAllBe(a => a.PolicyholderId == 1 && a.PolicyholderName != string.Empty);

        var target = firstPage.Items[0];
        var search = await SendAsync(new SearchAffiliatesQuery { Search = target.AffiliateNumber });
        search.Items.ShouldContain(a => a.Id == target.Id);
    }

    [Fact]
    public async Task CostSharingPolicies_ExposeTheConfiguredSplit()
    {
        var policy = (await SendAsync(new GetCostSharingPoliciesQuery())).ShouldHaveSingleItem();

        policy.InsurerPercentage.ShouldBe(70m);
        policy.AffiliatePercentage.ShouldBe(30m);
        policy.ServiceTypeId.ShouldBeNull();
    }
}
