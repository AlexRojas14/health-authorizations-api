using HealthAuthorizations.Application;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Authorizations.Create;
using HealthAuthorizations.Infrastructure;
using HealthAuthorizations.IntegrationTests.Persistence;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HealthAuthorizations.IntegrationTests.UseCases;

/// <summary>
/// Runs the use cases through MediatR with the same registrations as the API
/// (behaviors, validators, AutoMapper, EF Core) against the SQL Server container.
/// </summary>
public abstract class UseCaseTestBase : IAsyncDisposable
{
    protected const int ActiveAffiliateId = 2;
    protected const int InactiveAffiliateId = 20;
    protected const int ClinicProviderId = 6;
    protected const int PharmacyProviderId = 3;
    protected const int ConsultationId = 1;
    protected const int LaboratoryId = 4;

    private readonly ServiceProvider _services;

    protected UseCaseTestBase(SqlServerFixture fixture)
        : this(fixture, Guid.NewGuid().ToString("N"))
    {
    }

    private UseCaseTestBase(SqlServerFixture fixture, string correlationId)
    {
        Fixture = fixture;
        CorrelationId = correlationId;
        _services = BuildServices(fixture.ConnectionString, correlationId);
    }

    protected SqlServerFixture Fixture { get; }

    /// <summary>Unique per test, so the outbox rows of each test can be told apart.</summary>
    protected string CorrelationId { get; }

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected static DateOnly Yesterday => DateOnly.FromDateTime(DateTime.Now.AddDays(-1));

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>Each call uses its own scope, like separate HTTP requests.</summary>
    protected async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, Ct);
    }

    protected static CreateAuthorizationCommand NewCommand(
        int affiliateId = ActiveAffiliateId,
        int providerId = ClinicProviderId,
        string? idempotencyKey = null,
        IReadOnlyList<AuthorizationServiceInput>? services = null) =>
        new(
            affiliateId,
            providerId,
            Yesterday,
            "Control anual",
            null,
            services is { Count: > 0 }
                ? services
                : [new AuthorizationServiceInput(ConsultationId, "Consulta general", 1000m)],
            idempotencyKey);

    protected async Task<AuthorizationDetailDto> CreateAsync(CreateAuthorizationCommand? command = null) =>
        (await SendAsync(command ?? NewCommand())).Authorization;

    private static ServiceProvider BuildServices(string connectionString, string correlationId)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = connectionString })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUser>(new TestUser());
        services.AddSingleton<ICorrelationContext>(new TestCorrelation(correlationId));
        services.AddApplication(configuration);
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private sealed class TestUser : ICurrentUser
    {
        public string UserName => SqlServerFixture.TestUser;
    }

    private sealed class TestCorrelation(string correlationId) : ICorrelationContext
    {
        public string? CorrelationId => correlationId;
    }
}
