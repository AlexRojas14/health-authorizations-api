using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HealthAuthorizations.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HealthAuthorizations.IntegrationTests.Api;

/// <summary>
/// Hosts the real API in memory against the SQL Server container (already migrated),
/// with a test signing key and the demo users.
/// </summary>
public class ApiFactory(SqlServerFixture database) : WebApplicationFactory<Program>
{
    public const string ReaderUser = "reader";
    public const string OperatorUser = "operator";
    public const string SupervisorUser = "supervisor";

    private static readonly Dictionary<string, (string Password, string Hash, string Role)> Users = new()
    {
        [ReaderUser] = ("Reader#2026", "AQAAAAIAAYagAAAAELYs3i8WCE8RYvDGXsGCE0Ivd5FEiW8bvkgau1Eiox1VsL7zw814eDO3IxAWCsGI6w==", "Reader"),
        [OperatorUser] = ("Operator#2026", "AQAAAAIAAYagAAAAEP4ya7TRmVjXdreAiNCPEqjWAeDxN+gH7ROMBT8tH8PonXXEClv5uPBXJyaecKaAtg==", "Operator"),
        [SupervisorUser] = ("Supervisor#2026", "AQAAAAIAAYagAAAAEBTQMxujwZv+zxfoafehmATgL6sFE4SzAs/R1thQLuIdX6Xuv9M540Ay6oC5jt6DFQ==", "Supervisor"),
    };

    private readonly Dictionary<string, string> _tokens = [];
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    public static string PasswordOf(string userName) => Users[userName].Password;

    /// <summary>Client that sends a bearer token of the given demo user.</summary>
    public async Task<HttpClient> CreateClientAsAsync(string userName)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenForAsync(userName));
        return client;
    }

    protected virtual int TokenPermitLimit => 1000;

    protected virtual string ConnectionString => database.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "false");
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-with-at-least-32-chars");
        builder.UseSetting("RateLimiting:TokenPermitLimit", TokenPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:ApiPermitLimit", "100000");

        var index = 0;
        foreach (var (userName, user) in Users)
        {
            builder.UseSetting($"Authentication:Users:{index}:UserName", userName);
            builder.UseSetting($"Authentication:Users:{index}:PasswordHash", user.Hash);
            builder.UseSetting($"Authentication:Users:{index}:Roles:0", user.Role);
            index++;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tokenLock.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task<string> TokenForAsync(string userName)
    {
        await _tokenLock.WaitAsync();
        try
        {
            if (!_tokens.TryGetValue(userName, out var token))
            {
                using var client = CreateClient();
                var response = await client.PostAsJsonAsync(
                    "/api/v1/auth/token",
                    new { userName, password = PasswordOf(userName) });
                response.EnsureSuccessStatusCode();
                token = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["accessToken"]!.GetValue<string>();
                _tokens[userName] = token;
            }

            return token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }
}

/// <summary>Same API with a tiny token quota, to exercise the rate limiter.</summary>
public sealed class RateLimitedApiFactory(SqlServerFixture database) : ApiFactory(database)
{
    public const int TokenLimit = 2;

    protected override int TokenPermitLimit => TokenLimit;
}

/// <summary>Same API pointing to a SQL Server that does not exist, to exercise the readiness probe.</summary>
public sealed class UnreachableDatabaseApiFactory(SqlServerFixture database) : ApiFactory(database)
{
    protected override string ConnectionString =>
        "Server=127.0.0.1,1;Database=Nothing;User Id=sa;Password=unused;TrustServerCertificate=True;Connect Timeout=2";
}
