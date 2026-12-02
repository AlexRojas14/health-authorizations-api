using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace HealthAuthorizations.IntegrationTests.Api;

/// <summary>Authentication, role permissions and rate limiting.</summary>
public class SecurityApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string AuthorizationsUrl = "/api/v1/authorizations";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Token_WithValidCredentials_ReturnsASignedJwtWithTheRoles()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/token",
            new { userName = "OPERATOR", password = ApiFactory.PasswordOf(ApiFactory.OperatorUser) },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        body["tokenType"]!.GetValue<string>().ShouldBe("Bearer");
        body["expiresIn"]!.GetValue<int>().ShouldBe(3600);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body["accessToken"]!.GetValue<string>());
        jwt.Subject.ShouldBe(ApiFactory.OperatorUser);
        jwt.Claims.ShouldContain(c => c.Type == "role" && c.Value == "Operator");
        jwt.Issuer.ShouldBe("health-authorizations-api");
    }

    [Theory]
    [InlineData("operator", "wrong-password")]
    [InlineData("unknown", "Operator#2026")]
    [InlineData("", "")]
    public async Task Token_WithInvalidCredentials_Returns401(string userName, string password)
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/token", new { userName, password }, Ct);

        await ProblemAsync(response, HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/service-types", Ct);

        response.Headers.WwwAuthenticate.ShouldNotBeEmpty();
        await ProblemAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task ProtectedEndpoint_WithATamperedToken_Returns401()
    {
        using var client = await factory.CreateClientAsAsync(ApiFactory.ReaderUser);
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token[..^4] + "AAAA");

        await ProblemAsync(await client.GetAsync("/api/v1/service-types", Ct), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Documentation_IsPublic()
    {
        using var client = factory.CreateClient();

        (await client.GetAsync("/openapi/v1.json", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/scalar/v1", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reader_CanQueryButCannotWrite()
    {
        using var client = await factory.CreateClientAsAsync(ApiFactory.ReaderUser);

        (await client.GetAsync($"{AuthorizationsUrl}?pageSize=1", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ProblemAsync(await client.PostAsJsonAsync(AuthorizationsUrl, Body(), Ct), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Operator_CanCreateButCannotDeactivate()
    {
        using var client = await factory.CreateClientAsAsync(ApiFactory.OperatorUser);

        var created = await client.PostAsJsonAsync(AuthorizationsUrl, Body(), Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var json = JsonNode.Parse(await created.Content.ReadAsStringAsync(Ct))!;
        json["createdBy"]!.GetValue<string>().ShouldBe(ApiFactory.OperatorUser);

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"{AuthorizationsUrl}/{json["id"]}/status")
        {
            Content = JsonContent.Create(new { status = "Inactive", reason = "Duplicada" }),
        };
        request.Headers.IfMatch.Add(created.Headers.ETag!);

        await ProblemAsync(await client.SendAsync(request, Ct), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    private static object Body() => new
    {
        affiliateId = 4,
        providerId = 7,
        authorizationDate = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        services = new[] { new { serviceTypeId = 1, description = "Consulta", claimedAmount = 100m } },
    };

    internal static async Task ProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        problem["code"]!.GetValue<string>().ShouldBe(code);
        problem["detail"]!.GetValue<string>().ShouldNotBeNullOrWhiteSpace();
    }
}

public class RateLimitingApiTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    [Fact]
    public async Task Token_BeyondTheLimit_Returns429WithRetryAfter()
    {
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        for (var i = 0; i < RateLimitedApiFactory.TokenLimit; i++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/token", new { userName = "x", password = "y" }, ct);
        }

        var rejected = await client.PostAsJsonAsync("/api/v1/auth/token", new { userName = "x", password = "y" }, ct);

        rejected.Headers.RetryAfter.ShouldNotBeNull();
        await SecurityApiTests.ProblemAsync(rejected, HttpStatusCode.TooManyRequests, "TOO_MANY_REQUESTS");
    }
}
