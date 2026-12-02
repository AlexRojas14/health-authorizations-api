using System.Runtime.CompilerServices;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.UnitTests.Domain;

public class AuthorizationCreateTests
{
    [Fact]
    public void Create_WithValidData_SplitsEachServiceAndComputesTotals()
    {
        var data = TestData.Data(services:
        [
            new RequestedService(TestData.Consultation.Id, "Consulta general", 1000m),
            new RequestedService(TestData.Laboratory.Id, "Hemograma", 333.33m),
        ]);

        var authorization = Authorization.Create(1, data, TestData.Resolver(), TestData.Now);

        authorization.Details.Count.ShouldBe(2);
        var lab = authorization.Details.Single(d => d.ServiceTypeId == TestData.Laboratory.Id);
        lab.InsurerAmount.Value.ShouldBe(233.33m);
        lab.AffiliateAmount.Value.ShouldBe(100m);
        lab.InsurerPercentage.Value.ShouldBe(70m);
        lab.Description.ShouldBe("Hemograma");

        authorization.TotalClaimedAmount.Value.ShouldBe(1333.33m);
        authorization.TotalInsurerAmount.Value.ShouldBe(933.33m);
        authorization.TotalAffiliateAmount.Value.ShouldBe(400m);
    }

    [Fact]
    public void Create_AssignsReadableNumberAndActiveStatus()
    {
        var authorization = TestData.ValidAuthorization(id: 42);

        authorization.Id.ShouldBe(42);
        authorization.Number.ShouldBe("AUT-2026-00000042");
        authorization.Status.ShouldBe(AuthorizationStatus.Active);
        authorization.Diagnosis.ShouldBe("Dolor abdominal");
        authorization.Notes.ShouldBeNull();
        authorization.DeactivatedAt.ShouldBeNull();
    }

    [Fact]
    public void Create_TakesPolicyholderAndIntermediaryFromTheAffiliate()
    {
        var affiliate = TestData.Affiliate();

        var authorization = Authorization.Create(1, TestData.Data(affiliate), TestData.Resolver(), TestData.Now);

        authorization.AffiliateId.ShouldBe(affiliate.Id);
        authorization.PolicyholderId.ShouldBe(affiliate.PolicyholderId);
        authorization.IntermediaryId.ShouldBe(affiliate.Policyholder!.IntermediaryId);
        authorization.ProviderId.ShouldBe(TestData.Provider().Id);
    }

    [Fact]
    public void Create_StoresIdempotencyKeyAndRaisesEvent()
    {
        var authorization = Authorization.Create(7, TestData.Data(), TestData.Resolver(), TestData.Now, "  key-1 ");

        authorization.IdempotencyKey.ShouldBe("key-1");
        var created = authorization.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AuthorizationCreated>();
        created.AuthorizationId.ShouldBe(7);
        created.Number.ShouldBe(authorization.Number);
        created.TotalInsurerAmount.ShouldBe(700m);
        created.TotalAffiliateAmount.ShouldBe(300m);
        created.OccurredAt.ShouldBe(TestData.Now);
        created.EventId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Create_UsesServiceSpecificPolicy()
    {
        var emergencies = new CostSharingPolicy(2, Percentage.Create(90m), new DateOnly(2026, 1, 1), serviceTypeId: TestData.Emergency.Id);
        var data = TestData.Data(services: [new RequestedService(TestData.Emergency.Id, "Atención de emergencia", 500m)]);

        var authorization = Authorization.Create(1, data, TestData.Resolver(emergencies), TestData.Now);

        var detail = authorization.Details.ShouldHaveSingleItem();
        detail.InsurerPercentage.Value.ShouldBe(90m);
        detail.InsurerAmount.Value.ShouldBe(450m);
        detail.AffiliateAmount.Value.ShouldBe(50m);
    }

    [Fact]
    public void Create_WithoutServices_ThrowsDomainException()
    {
        var data = TestData.Data() with { Services = [] };

        ShouldFailWith(data, ErrorCodes.NoServices);
    }

    [Fact]
    public void Create_WithMoreServicesThanAllowed_ThrowsDomainException()
    {
        var services = Enumerable.Range(0, Authorization.MaxServices + 1)
            .Select(i => new RequestedService(TestData.Consultation.Id, $"Servicio {i}", 10m))
            .ToArray();

        ShouldFailWith(TestData.Data(services: services), ErrorCodes.TooManyServices);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_WithNonPositiveClaimedAmount_ThrowsDomainException(int amount)
    {
        var data = TestData.Data(services: [new RequestedService(TestData.Consultation.Id, "Consulta", amount)]);

        ShouldFailWith(data, ErrorCodes.InvalidClaimedAmount);
    }

    [Fact]
    public void Create_WithInactiveAffiliate_ThrowsDomainException()
    {
        var affiliate = TestData.Affiliate();
        affiliate.Deactivate();

        ShouldFailWith(TestData.Data(affiliate), ErrorCodes.InactiveAffiliate);
    }

    [Fact]
    public void Create_WithInactiveProvider_ThrowsDomainException()
    {
        var provider = TestData.Provider();
        provider.Deactivate();

        ShouldFailWith(TestData.Data(provider: provider), ErrorCodes.InactiveProvider);
    }

    [Fact]
    public void Create_WithServiceNotAllowedForProviderType_ThrowsDomainException()
    {
        var pharmacy = TestData.Provider(TestData.Pharmacy());
        var data = TestData.Data(provider: pharmacy, services: [new RequestedService(TestData.Hospitalization.Id, "Internamiento", 5000m)]);

        ShouldFailWith(data, ErrorCodes.ServiceNotAllowed);
    }

    [Fact]
    public void Create_WithFutureDate_ThrowsDomainException()
    {
        ShouldFailWith(TestData.Data(date: TestData.Today.AddDays(1)), ErrorCodes.FutureDate);
    }

    [Fact]
    public void Create_WithBlankDescription_ThrowsRequiredField()
    {
        var data = TestData.Data(services: [new RequestedService(TestData.Consultation.Id, " ", 100m)]);

        ShouldFailWith(data, ErrorCodes.RequiredField);
    }

    [Fact]
    public void Create_WithoutLoadedRelationships_ThrowsProgrammingError()
    {
        var withoutPolicyholder = (Affiliate)RuntimeHelpers.GetUninitializedObject(typeof(Affiliate));
        typeof(Affiliate).GetProperty(nameof(Affiliate.IsActive))!.SetValue(withoutPolicyholder, true);

        Should.Throw<InvalidOperationException>(() =>
            Authorization.Create(1, TestData.Data(withoutPolicyholder), TestData.Resolver(), TestData.Now));
    }

    private static void ShouldFailWith(AuthorizationData data, string code)
    {
        var ex = Should.Throw<DomainException>(() =>
            Authorization.Create(1, data, TestData.Resolver(), TestData.Now));

        ex.Code.ShouldBe(code);
    }
}

public class AuthorizationChangeTests
{
    [Fact]
    public void Update_ReplacesServicesRecomputesAndRaisesEvent()
    {
        var authorization = TestData.ValidAuthorization();
        authorization.ClearDomainEvents();
        var newData = TestData.Data(services:
        [
            new RequestedService(TestData.Laboratory.Id, "Perfil lipídico", 200m),
            new RequestedService(TestData.Laboratory.Id, "Glucosa", 50m),
        ]) with { Notes = "  Ayuno de 8 horas " };

        authorization.Update(newData, TestData.Resolver(), TestData.Now);

        authorization.Details.Count.ShouldBe(2);
        authorization.Details.ShouldAllBe(d => d.ServiceTypeId == TestData.Laboratory.Id);
        authorization.TotalClaimedAmount.Value.ShouldBe(250m);
        authorization.TotalInsurerAmount.Value.ShouldBe(175m);
        authorization.TotalAffiliateAmount.Value.ShouldBe(75m);
        authorization.Notes.ShouldBe("Ayuno de 8 horas");
        authorization.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AuthorizationUpdated>().TotalClaimedAmount.ShouldBe(250m);
    }

    [Fact]
    public void Update_InactiveAuthorization_ThrowsConflict()
    {
        var authorization = TestData.ValidAuthorization();
        authorization.ChangeStatus(AuthorizationStatus.Inactive, "Duplicada", TestData.Now);

        var ex = Should.Throw<DomainConflictException>(() =>
            authorization.Update(TestData.Data(), TestData.Resolver(), TestData.Now));

        ex.Code.ShouldBe(ErrorCodes.InactiveAuthorization);
    }

    [Fact]
    public void Update_WithInvalidData_LeavesAuthorizationUntouched()
    {
        var authorization = TestData.ValidAuthorization();
        var invalidData = TestData.Data(services:
        [
            new RequestedService(TestData.Consultation.Id, "Consulta", 300m),
            new RequestedService(TestData.Consultation.Id, "Consulta", -1m),
        ]);

        Should.Throw<DomainException>(() => authorization.Update(invalidData, TestData.Resolver(), TestData.Now));

        authorization.Details.ShouldHaveSingleItem().ClaimedAmount.Value.ShouldBe(1000m);
        authorization.TotalClaimedAmount.Value.ShouldBe(1000m);
    }

    [Fact]
    public void ChangeStatus_ToInactive_KeepsHistoryAndRaisesEvent()
    {
        var authorization = TestData.ValidAuthorization();
        authorization.ClearDomainEvents();

        authorization.ChangeStatus(AuthorizationStatus.Inactive, "  Registrada por error ", TestData.Now);

        authorization.Status.ShouldBe(AuthorizationStatus.Inactive);
        authorization.DeactivationReason.ShouldBe("Registrada por error");
        authorization.DeactivatedAt.ShouldBe(TestData.Now);
        authorization.Details.ShouldNotBeEmpty();
        var changed = authorization.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AuthorizationStatusChanged>();
        changed.PreviousStatus.ShouldBe(AuthorizationStatus.Active);
        changed.NewStatus.ShouldBe(AuthorizationStatus.Inactive);
        changed.Reason.ShouldBe("Registrada por error");
    }

    [Theory]
    [InlineData(AuthorizationStatus.Active)]
    [InlineData(AuthorizationStatus.Inactive)]
    public void ChangeStatus_FromInactive_ThrowsConflict(AuthorizationStatus target)
    {
        var authorization = TestData.ValidAuthorization();
        authorization.ChangeStatus(AuthorizationStatus.Inactive, "Duplicada", TestData.Now);

        var ex = Should.Throw<DomainConflictException>(() => authorization.ChangeStatus(target, "Otra vez", TestData.Now));

        ex.Code.ShouldBe(ErrorCodes.InvalidStatusTransition);
    }

    [Fact]
    public void ChangeStatus_ToSameStatus_ThrowsConflict()
    {
        var authorization = TestData.ValidAuthorization();

        Should.Throw<DomainConflictException>(() =>
            authorization.ChangeStatus(AuthorizationStatus.Active, "Sin cambio", TestData.Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ChangeStatus_WithoutReason_ThrowsDomainException(string? reason)
    {
        var authorization = TestData.ValidAuthorization();

        var ex = Should.Throw<DomainException>(() =>
            authorization.ChangeStatus(AuthorizationStatus.Inactive, reason, TestData.Now));

        ex.Code.ShouldBe(ErrorCodes.ReasonRequired);
        authorization.Status.ShouldBe(AuthorizationStatus.Active);
    }
}
