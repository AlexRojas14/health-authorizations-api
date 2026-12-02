using AutoMapper;
using FluentValidation;
using FluentValidation.Results;
using HealthAuthorizations.Application;
using HealthAuthorizations.Application.Common.Behaviors;
using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Application.Common.Pagination;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.ValueObjects;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HealthAuthorizations.UnitTests.Application;

public class KeysetCursorTests
{
    [Fact]
    public void Encode_RoundTrips()
    {
        var cursor = new KeysetCursor(new DateOnly(2026, 11, 30), 123_456_789);

        var encoded = cursor.Encode();

        encoded.ShouldNotContain("=");
        KeysetCursor.TryDecode(encoded, out var decoded).ShouldBeTrue();
        decoded.ShouldBe(cursor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64 !")]
    [InlineData("MjAyNi0xMS0zMA")] // "2026-11-30" without id
    [InlineData("YWJjfGRlZg")] // "abc|def"
    [InlineData("MjAyNi0xMS0zMHwtNQ")] // negative id
    public void TryDecode_RejectsInvalidValues(string? value)
    {
        KeysetCursor.TryDecode(value, out var cursor).ShouldBeFalse();
        cursor.ShouldBeNull();
    }

    [Fact]
    public void TryDecode_RejectsOversizedValues() =>
        KeysetCursor.TryDecode(new string('A', 65), out _).ShouldBeFalse();
}

public class ConcurrencyTokenTests
{
    [Fact]
    public void Encode_RoundTrips()
    {
        byte[] version = [0, 0, 0, 0, 0, 0, 7, 209];

        ConcurrencyToken.Decode(ConcurrencyToken.Encode(version)).ShouldBe(version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("###")]
    [InlineData("AQID")] // valid Base64 but only 3 bytes
    public void TryDecode_RejectsInvalidValues(string? token) =>
        ConcurrencyToken.TryDecode(token, out _).ShouldBeFalse();

    [Fact]
    public void Decode_ThrowsForInvalidValues() =>
        Should.Throw<ArgumentException>(() => ConcurrencyToken.Decode("invalid"));
}

public class PaginationTests
{
    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    public void PagedList_CalculatesTotalPages(int total, int pageSize, int expectedPages) =>
        new PagedList<int>([], 1, pageSize, total).TotalPages.ShouldBe(expectedPages);

    [Fact]
    public void CursorPage_HasMoreOnlyWithNextCursor()
    {
        new CursorPage<int>([1], 1, "abc").HasMore.ShouldBeTrue();
        new CursorPage<int>([1], 1, null).HasMore.ShouldBeFalse();
    }
}

public class ApplicationRegistrationTests
{
    [Fact]
    public void AutoMapperConfiguration_IsValid()
    {
        using var provider = BuildProvider();

        provider.GetRequiredService<IMapper>().ConfigurationProvider.AssertConfigurationIsValid();
    }

    [Fact]
    public void ValueObjects_AreMappedToNumbers()
    {
        using var provider = BuildProvider();
        var mapper = provider.GetRequiredService<IMapper>();

        mapper.Map<decimal>(Money.Create(12.34m)).ShouldBe(12.34m);
        mapper.Map<decimal>(Percentage.Create(70m)).ShouldBe(70m);
    }

    [Fact]
    public void Validators_AreRegisteredWithSpanishMessages()
    {
        using var provider = BuildProvider();
        var validator = provider.GetRequiredService<IValidator<HealthAuthorizations.Application.Catalogs.SearchAffiliatesQuery>>();

        var result = validator.Validate(new HealthAuthorizations.Application.Catalogs.SearchAffiliatesQuery { Page = 0 });

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldContain("página");
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication(Substitute.For<IConfiguration>());
        return services.BuildServiceProvider();
    }
}

public class ValidationBehaviorTests
{
    public sealed record Ping(string Value) : IRequest<string>;

    [Fact]
    public async Task Handle_CallsTheHandlerWhenValid()
    {
        var behavior = new ValidationBehavior<Ping, string>([new PingValidator()]);

        var response = await behavior.Handle(new Ping("ok"), _ => Task.FromResult("pong"), CancellationToken.None);

        response.ShouldBe("pong");
    }

    [Fact]
    public async Task Handle_ThrowsWithAllFailuresAndSkipsTheHandler()
    {
        var behavior = new ValidationBehavior<Ping, string>([new PingValidator(), new PingValidator()]);
        var called = false;

        var ex = await Should.ThrowAsync<ValidationException>(() => behavior.Handle(
            new Ping(string.Empty),
            _ =>
            {
                called = true;
                return Task.FromResult("pong");
            },
            CancellationToken.None));

        ex.Errors.Count().ShouldBe(2);
        called.ShouldBeFalse();
    }

    private sealed class PingValidator : AbstractValidator<Ping>
    {
        public PingValidator() => RuleFor(x => x.Value).NotEmpty();
    }
}

public class LoggingBehaviorTests
{
    public sealed record Ping : IRequest<string>;

    public static TheoryData<Exception> Failures => new()
    {
        new ValidationException([new ValidationFailure("Value", "error")]),
        new DomainException("CODE", "message"),
        new NotFoundException("la autorización", 1),
        new ConcurrencyConflictException(),
        new InvalidOperationException("unexpected"),
    };

    [Fact]
    public async Task Handle_ReturnsTheResponse()
    {
        var behavior = new LoggingBehavior<Ping, string>(NullLogger<LoggingBehavior<Ping, string>>.Instance);

        (await behavior.Handle(new Ping(), _ => Task.FromResult("pong"), CancellationToken.None)).ShouldBe("pong");
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Handle_RethrowsTheOriginalException(Exception failure)
    {
        var behavior = new LoggingBehavior<Ping, string>(NullLogger<LoggingBehavior<Ping, string>>.Instance);

        var thrown = await Should.ThrowAsync<Exception>(() =>
            behavior.Handle(new Ping(), _ => throw failure, CancellationToken.None));

        thrown.ShouldBeSameAs(failure);
    }
}
