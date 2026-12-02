using HealthAuthorizations.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HealthAuthorizations.IntegrationTests.Api;

/// <summary>Hosts the real API in memory against the SQL Server container (already migrated).</summary>
public sealed class ApiFactory(SqlServerFixture database) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", database.ConnectionString);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "false");
    }
}
