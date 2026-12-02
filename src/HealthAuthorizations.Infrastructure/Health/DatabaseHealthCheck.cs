using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HealthAuthorizations.Infrastructure.Health;

/// <summary>
/// Readiness probe of SQL Server. It opens its own short-lived connection without the
/// EF Core retry strategy: a probe must answer quickly, and retrying is the job of
/// the orchestrator that calls it again.
/// </summary>
internal sealed class DatabaseHealthCheck(IConfiguration configuration) : IHealthCheck
{
    private const int TimeoutSeconds = 3;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var connectionString = new SqlConnectionStringBuilder(
                configuration.GetConnectionString(DependencyInjection.ConnectionStringName))
            {
                ConnectTimeout = TimeoutSeconds,
                ConnectRetryCount = 0,
            }.ConnectionString;

            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand("SELECT 1", connection) { CommandTimeout = TimeoutSeconds };
            await command.ExecuteScalarAsync(cancellationToken);

            return HealthCheckResult.Healthy("SQL Server responde.");
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException or TimeoutException)
        {
            // The exception goes to the logs, not to the response, so no server details leak.
            return new HealthCheckResult(context.Registration.FailureStatus, "SQL Server no responde.", ex);
        }
    }
}
