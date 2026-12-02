using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Infrastructure.Persistence;
using HealthAuthorizations.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(HealthAuthorizations.IntegrationTests.Persistence.SqlServerFixture))]

namespace HealthAuthorizations.IntegrationTests.Persistence;

/// <summary>
/// Starts one disposable SQL Server container for the whole test assembly and
/// applies the real migrations, so tests run against the same schema as production.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public const string TestUser = "integration-test";

    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithEnvironment("MSSQL_MEMORY_LIMIT_MB", "1024")
        .Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        ConnectionString = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "HealthAuthorizationsTests",
        }.ConnectionString;

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync();
    }

    /// <summary>
    /// Creates and migrates another database in the same container, for tests that must not
    /// see the rows other tests write in parallel (for example, the outbox processor).
    /// </summary>
    public async Task<string> CreateDatabaseAsync(string name)
    {
        var connectionString = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(ConnectionString)
        {
            InitialCatalog = name,
        }.ConnectionString;

        await using var dbContext = CreateDbContext(connectionString: connectionString);
        await dbContext.Database.MigrateAsync();
        return connectionString;
    }

    public ApplicationDbContext CreateDbContext(TimeProvider? timeProvider = null, string? connectionString = null)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString ?? ConnectionString)
            .AddInterceptors(new AuditingInterceptor(new FixedUser(TestUser), timeProvider ?? TimeProvider.System))
            .Options;

        return new ApplicationDbContext(options);
    }

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    private sealed class FixedUser(string userName) : ICurrentUser
    {
        public string UserName => userName;
    }
}
