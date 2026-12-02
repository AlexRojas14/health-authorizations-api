using FluentValidation;
using HealthAuthorizations.Application.Authorizations.ChangeStatus;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Authorizations.Get;
using HealthAuthorizations.Application.Authorizations.Update;
using HealthAuthorizations.Application.Common;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.IntegrationTests.Persistence;

namespace HealthAuthorizations.IntegrationTests.UseCases;

public class AuthorizationCommandTests(SqlServerFixture fixture) : UseCaseTestBase(fixture)
{
    [Fact]
    public async Task Create_ReturnsTheAuthorizationWithItsCostSplit()
    {
        var result = await SendAsync(NewCommand(services:
        [
            new AuthorizationServiceInput(ConsultationId, "Consulta general", 1500m),
            new AuthorizationServiceInput(LaboratoryId, "Hemograma", 333.33m),
        ]));

        result.Created.ShouldBeTrue();
        var authorization = result.Authorization;
        authorization.Number.ShouldStartWith("AUT-");
        authorization.Status.ShouldBe(AuthorizationStatus.Active);
        authorization.Affiliate.Id.ShouldBe(ActiveAffiliateId);
        authorization.Affiliate.Name.ShouldNotBeNullOrWhiteSpace();
        authorization.Provider.Name.ShouldBe("Centro Médico del Este");
        authorization.Policyholder.Name.ShouldNotBeNullOrWhiteSpace();
        authorization.TotalClaimedAmount.ShouldBe(1833.33m);
        authorization.TotalInsurerAmount.ShouldBe(1283.33m);
        authorization.TotalAffiliateAmount.ShouldBe(550m);
        authorization.Services.Count.ShouldBe(2);
        authorization.Services.ShouldAllBe(s => s.InsurerPercentage == 70m);
        authorization.Services[1].ServiceTypeName.ShouldBe("Laboratorio");
        authorization.CreatedBy.ShouldBe(SqlServerFixture.TestUser);
        authorization.Version.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Create_WithInvalidInput_FailsValidationBeforeTouchingTheDatabase()
    {
        var ex = await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(NewCommand() with { Services = [] }));

        ex.Errors.ShouldContain(e => e.ErrorMessage.Contains("al menos un servicio"));
    }

    [Theory]
    [InlineData(9999, ClinicProviderId, ConsultationId, ApplicationErrorCodes.AffiliateNotFound)]
    [InlineData(ActiveAffiliateId, 9999, ConsultationId, ApplicationErrorCodes.ProviderNotFound)]
    [InlineData(ActiveAffiliateId, ClinicProviderId, 9999, ApplicationErrorCodes.ServiceTypeNotFound)]
    [InlineData(InactiveAffiliateId, ClinicProviderId, ConsultationId, ErrorCodes.InactiveAffiliate)]
    [InlineData(ActiveAffiliateId, PharmacyProviderId, ConsultationId, ErrorCodes.ServiceNotAllowed)]
    public async Task Create_RejectsInvalidReferences(int affiliateId, int providerId, int serviceTypeId, string expectedCode)
    {
        var command = NewCommand(affiliateId, providerId, services: [new AuthorizationServiceInput(serviceTypeId, "Servicio", 10m)]);

        var ex = await Should.ThrowAsync<DomainException>(() => SendAsync(command));

        ex.Code.ShouldBe(expectedCode);
    }

    [Fact]
    public async Task Create_RepeatedWithTheSameKey_ReturnsTheOriginal()
    {
        var command = NewCommand(idempotencyKey: Guid.NewGuid().ToString());

        var first = await SendAsync(command);
        var second = await SendAsync(command);

        first.Created.ShouldBeTrue();
        second.Created.ShouldBeFalse();
        second.Authorization.Id.ShouldBe(first.Authorization.Id);
    }

    [Fact]
    public async Task Create_ConcurrentRequestsWithTheSameKey_CreateOnlyOne()
    {
        var command = NewCommand(idempotencyKey: Guid.NewGuid().ToString());

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendAsync(command)));

        results.Select(r => r.Authorization.Id).Distinct().ShouldHaveSingleItem();
        results.Count(r => r.Created).ShouldBe(1);
    }

    [Fact]
    public async Task Create_ReusingAKeyWithDifferentData_IsRejected()
    {
        var key = Guid.NewGuid().ToString();
        await SendAsync(NewCommand(idempotencyKey: key));

        var ex = await Should.ThrowAsync<DomainException>(() =>
            SendAsync(NewCommand(idempotencyKey: key) with { Diagnosis = "Otro diagnóstico" }));

        ex.Code.ShouldBe(ApplicationErrorCodes.IdempotencyKeyReused);
    }

    [Fact]
    public async Task Update_WithTheCurrentVersion_ReplacesTheServices()
    {
        var created = await CreateAsync();

        var updated = await SendAsync(new UpdateAuthorizationCommand(
            created.Id,
            created.Version,
            ActiveAffiliateId,
            ClinicProviderId,
            Yesterday,
            "Diagnóstico corregido",
            "Nota",
            [new AuthorizationServiceInput(LaboratoryId, "Perfil lipídico", 200m)]));

        updated.Diagnosis.ShouldBe("Diagnóstico corregido");
        updated.Services.ShouldHaveSingleItem().ServiceTypeId.ShouldBe(LaboratoryId);
        updated.TotalInsurerAmount.ShouldBe(140m);
        updated.ModifiedBy.ShouldBe(SqlServerFixture.TestUser);
        updated.Version.ShouldNotBe(created.Version);
    }

    [Fact]
    public async Task Update_WithAnOutdatedVersion_IsRejected()
    {
        var created = await CreateAsync();
        await SendAsync(Update(created, "Primer cambio"));

        await Should.ThrowAsync<ConcurrencyConflictException>(() => SendAsync(Update(created, "Segundo cambio")));
    }

    [Fact]
    public async Task ChangeStatus_DeactivatesAndKeepsTheHistory()
    {
        var created = await CreateAsync();

        var deactivated = await SendAsync(new ChangeAuthorizationStatusCommand(
            created.Id, created.Version, AuthorizationStatus.Inactive, "Registrada por error"));

        deactivated.Status.ShouldBe(AuthorizationStatus.Inactive);
        deactivated.DeactivationReason.ShouldBe("Registrada por error");
        deactivated.DeactivatedAt.ShouldNotBeNull();
        (await SendAsync(new GetAuthorizationByIdQuery(created.Id))).Services.ShouldNotBeEmpty();

        var ex = await Should.ThrowAsync<DomainConflictException>(() => SendAsync(Update(deactivated, "Cambio")));
        ex.Code.ShouldBe(ErrorCodes.InactiveAuthorization);
    }

    [Fact]
    public async Task ChangeStatus_WithAnOutdatedVersion_IsRejected()
    {
        var created = await CreateAsync();
        await SendAsync(Update(created, "Cambio"));

        await Should.ThrowAsync<ConcurrencyConflictException>(() => SendAsync(new ChangeAuthorizationStatusCommand(
            created.Id, created.Version, AuthorizationStatus.Inactive, "Duplicada")));
    }

    [Fact]
    public async Task MissingAuthorization_IsNotFound()
    {
        await Should.ThrowAsync<NotFoundException>(() => SendAsync(new GetAuthorizationByIdQuery(long.MaxValue)));
        await Should.ThrowAsync<NotFoundException>(() => SendAsync(new ChangeAuthorizationStatusCommand(
            long.MaxValue, Convert.ToBase64String(new byte[8]), AuthorizationStatus.Inactive, "Motivo")));
    }

    private static UpdateAuthorizationCommand Update(AuthorizationDetailDto current, string diagnosis) =>
        new(
            current.Id,
            current.Version,
            current.Affiliate.Id,
            current.Provider.Id,
            current.AuthorizationDate,
            diagnosis,
            null,
            [new AuthorizationServiceInput(ConsultationId, "Consulta general", 1000m)]);
}
