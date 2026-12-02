using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HealthAuthorizations.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tool and the migrations bundle, so they do not require
/// running the API or having secrets configured.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Design-time only: used by dotnet ef and the migrations bundle.")]
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    private const string DefaultConnectionString =
        "Server=localhost,14333;Database=HealthAuthorizations;Integrated Security=false;TrustServerCertificate=True";

    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? DefaultConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new ApplicationDbContext(options);
    }
}
