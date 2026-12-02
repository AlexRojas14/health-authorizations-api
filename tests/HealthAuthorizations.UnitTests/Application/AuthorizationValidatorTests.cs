using HealthAuthorizations.Application.Authorizations.ChangeStatus;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Authorizations.Create;
using HealthAuthorizations.Application.Authorizations.List;
using HealthAuthorizations.Application.Authorizations.Update;
using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Application.Common.Pagination;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.UnitTests.Domain;

namespace HealthAuthorizations.UnitTests.Application;

public class CreateAuthorizationValidatorTests
{
    private readonly CreateAuthorizationValidator _validator = new();

    [Fact]
    public void ValidCommand_Passes() =>
        _validator.Validate(Command()).IsValid.ShouldBeTrue();

    [Fact]
    public void WithoutServices_Fails() =>
        ErrorsFor(Command() with { Services = [] }).ShouldContain(e => e.Contains("al menos un servicio"));

    [Fact]
    public void TooManyServices_Fails()
    {
        var services = Enumerable.Range(0, Authorization.MaxServices + 1)
            .Select(_ => new AuthorizationServiceInput(1, "Consulta", 10m))
            .ToList();

        ErrorsFor(Command() with { Services = services }).ShouldContain(e => e.Contains("como máximo"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.123)]
    [InlineData(10_000_000_000_000_000)]
    public void InvalidClaimedAmount_Fails(decimal amount) =>
        _validator.Validate(Command(amount: amount)).IsValid.ShouldBeFalse();

    [Fact]
    public void AmountWithTrailingZeros_Passes() =>
        _validator.Validate(Command(amount: 10.500m)).IsValid.ShouldBeTrue();

    [Fact]
    public void MissingReferences_Fail()
    {
        var errors = ErrorsFor(Command() with { AffiliateId = 0, ProviderId = -1, AuthorizationDate = default });

        errors.Count.ShouldBe(3);
    }

    [Fact]
    public void InvalidService_Fails() =>
        ErrorsFor(Command() with { Services = [new AuthorizationServiceInput(0, " ", 10m)] }).Count.ShouldBe(2);

    [Fact]
    public void LongTexts_Fail() =>
        ErrorsFor(Command() with
        {
            Diagnosis = new string('d', 501),
            Notes = new string('n', 1001),
            IdempotencyKey = new string('k', 101),
        }).Count.ShouldBe(3);

    internal static CreateAuthorizationCommand Command(decimal amount = 1000m) =>
        new(1, 5, TestData.Today, "Control", null, [new AuthorizationServiceInput(1, "Consulta", amount)], "key-1");

    private List<string> ErrorsFor(CreateAuthorizationCommand command) =>
        [.. _validator.Validate(command).Errors.Select(e => e.ErrorMessage)];
}

public class UpdateAndStatusValidatorTests
{
    private static readonly string Version = ConcurrencyToken.Encode([0, 0, 0, 0, 0, 0, 0, 1]);

    [Fact]
    public void Update_RequiresAValidVersion()
    {
        var validator = new UpdateAuthorizationValidator();
        var command = new UpdateAuthorizationCommand(
            1, Version, 1, 5, TestData.Today, null, null, [new AuthorizationServiceInput(1, "Consulta", 10m)]);

        validator.Validate(command).IsValid.ShouldBeTrue();
        validator.Validate(command with { ExpectedVersion = "bad" }).IsValid.ShouldBeFalse();
        validator.Validate(command with { Id = 0 }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void ChangeStatus_RequiresReasonStatusAndVersion()
    {
        var validator = new ChangeAuthorizationStatusValidator();
        var command = new ChangeAuthorizationStatusCommand(1, Version, AuthorizationStatus.Inactive, "Duplicada");

        validator.Validate(command).IsValid.ShouldBeTrue();
        validator.Validate(command with { Reason = " " }).IsValid.ShouldBeFalse();
        validator.Validate(command with { Status = (AuthorizationStatus)9 }).IsValid.ShouldBeFalse();
        validator.Validate(command with { ExpectedVersion = string.Empty }).IsValid.ShouldBeFalse();
    }
}

public class ListAuthorizationsValidatorTests
{
    private readonly ListAuthorizationsValidator _validator = new();

    [Fact]
    public void Defaults_Pass() => _validator.Validate(new ListAuthorizationsQuery()).IsValid.ShouldBeTrue();

    [Fact]
    public void ValidCursor_Passes() =>
        _validator.Validate(new ListAuthorizationsQuery { Cursor = new KeysetCursor(TestData.Today, 10).Encode() })
            .IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void PageSizeOutOfRange_Fails(int pageSize) =>
        _validator.Validate(new ListAuthorizationsQuery { PageSize = pageSize }).IsValid.ShouldBeFalse();

    [Fact]
    public void InvalidCursor_Fails() =>
        _validator.Validate(new ListAuthorizationsQuery { Cursor = "nope" }).IsValid.ShouldBeFalse();

    [Fact]
    public void InvertedDateRange_Fails() =>
        _validator.Validate(new ListAuthorizationsQuery
        {
            DateFrom = TestData.Today,
            DateTo = TestData.Today.AddDays(-1),
        }).IsValid.ShouldBeFalse();
}

public class IdempotentRequestMatcherTests
{
    private readonly Authorization _existing = Authorization.Create(
        1,
        TestData.Data(services:
        [
            new RequestedService(TestData.Consultation.Id, "Consulta general", 1000m),
            new RequestedService(TestData.Laboratory.Id, "Hemograma", 250m),
        ]),
        TestData.Resolver(),
        TestData.Now,
        "key-1");

    [Fact]
    public void SameRequest_InAnyServiceOrder_Matches() =>
        IdempotentRequestMatcher.Matches(_existing, Request()).ShouldBeTrue();

    [Fact]
    public void DifferentServices_DoNotMatch() =>
        IdempotentRequestMatcher.Matches(_existing, Request() with
        {
            Services = [new AuthorizationServiceInput(TestData.Consultation.Id, "Consulta general", 1000m)],
        }).ShouldBeFalse();

    [Fact]
    public void DifferentAmount_DoesNotMatch() =>
        IdempotentRequestMatcher.Matches(_existing, Request(laboratoryAmount: 251m)).ShouldBeFalse();

    [Fact]
    public void DifferentHeader_DoesNotMatch()
    {
        IdempotentRequestMatcher.Matches(_existing, Request() with { AffiliateId = 99 }).ShouldBeFalse();
        IdempotentRequestMatcher.Matches(_existing, Request() with { Diagnosis = "Otro" }).ShouldBeFalse();
        IdempotentRequestMatcher.Matches(_existing, Request() with { AuthorizationDate = TestData.Today.AddDays(-1) })
            .ShouldBeFalse();
    }

    private static CreateAuthorizationCommand Request(decimal laboratoryAmount = 250m) =>
        new(
            TestData.Affiliate().Id,
            TestData.Provider().Id,
            TestData.Today,
            " Dolor abdominal ",
            "  ",
            [
                new AuthorizationServiceInput(TestData.Laboratory.Id, "Hemograma ", laboratoryAmount),
                new AuthorizationServiceInput(TestData.Consultation.Id, "Consulta general", 1000m),
            ],
            "key-1");
}
