using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.UnitTests.Domain;

public class CatalogTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_WithoutCode_ThrowsRequiredField(string? code)
    {
        var ex = Should.Throw<DomainException>(() => new ServiceType(1, code!, "Consulta"));

        ex.Code.ShouldBe(ErrorCodes.RequiredField);
    }

    [Fact]
    public void Create_TrimsValuesAndStartsActive()
    {
        var type = new ServiceType(1, "  CONS ", " Consulta ");

        type.Code.ShouldBe("CONS");
        type.Name.ShouldBe("Consulta");
        type.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Deactivate_MarksAsInactive()
    {
        var provider = TestData.Provider();
        var affiliate = TestData.Affiliate();

        provider.Deactivate();
        affiliate.Deactivate();

        provider.IsActive.ShouldBeFalse();
        affiliate.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void AllowService_DoesNotDuplicateAndCanBeQueried()
    {
        var pharmacy = TestData.Pharmacy();

        pharmacy.AllowService(TestData.Laboratory);
        pharmacy.AllowService(TestData.Laboratory);

        pharmacy.AllowedServices.Count.ShouldBe(1);
        pharmacy.Allows(TestData.Laboratory.Id).ShouldBeTrue();
        pharmacy.Allows(TestData.Hospitalization.Id).ShouldBeFalse();
    }

    [Fact]
    public void Relationships_AreAssignedWithTheirIds()
    {
        var intermediary = TestData.Intermediary();
        var policyholder = TestData.Policyholder(intermediary);
        var affiliate = TestData.Affiliate(policyholder);
        var provider = TestData.Provider();

        policyholder.IntermediaryId.ShouldBe(intermediary.Id);
        policyholder.TaxId.ShouldBe("101000001");
        intermediary.DocumentNumber.ShouldBe("131000001");
        affiliate.PolicyholderId.ShouldBe(policyholder.Id);
        affiliate.FullName.ShouldBe("Ana Pérez");
        affiliate.AffiliateNumber.ShouldBe("AF-0001");
        affiliate.DocumentNumber.ShouldBe("00100000001");
        affiliate.BirthDate.ShouldBe(new DateOnly(1990, 5, 20));
        provider.ProviderTypeId.ShouldBe(provider.ProviderType!.Id);
    }

    [Fact]
    public void Policyholder_WithoutIntermediary_IsValid()
    {
        var policyholder = new Policyholder(1, "POL-02", "Cliente Directo", "101000002");

        policyholder.IntermediaryId.ShouldBeNull();
        policyholder.Intermediary.ShouldBeNull();
    }
}
