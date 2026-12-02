using System.Net;
using System.Text.Json.Nodes;

namespace HealthAuthorizations.IntegrationTests.Api;

/// <summary>Health probes and correlation ids.</summary>
public class ReliabilityApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string CorrelationHeader = "X-Correlation-Id";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Liveness_IsPublicAndDoesNotTouchDependencies()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        body["status"]!.GetValue<string>().ShouldBe("Healthy");
        body["checks"]!.AsObject().Count.ShouldBe(0);
    }

    [Fact]
    public async Task Readiness_ChecksTheDatabase()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        body["checks"]!["sqlserver"]!["status"]!.GetValue<string>().ShouldBe("Healthy");
    }

    [Fact]
    public async Task CorrelationId_SentByTheCaller_IsEchoed()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add(CorrelationHeader, "ticket-4521.retry_2");

        var response = await client.SendAsync(request, Ct);

        response.Headers.GetValues(CorrelationHeader).ShouldHaveSingleItem().ShouldBe("ticket-4521.retry_2");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("contains spaces and <script>")]
    [InlineData("an-id-that-is-far-too-long-to-be-accepted-because-it-exceeds-64-characters")]
    public async Task CorrelationId_MissingOrUnsafe_IsReplacedWithANewOne(string? sent)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        if (sent is not null)
        {
            request.Headers.TryAddWithoutValidation(CorrelationHeader, sent);
        }

        var response = await client.SendAsync(request, Ct);

        response.Headers.GetValues(CorrelationHeader).ShouldHaveSingleItem().ShouldMatch("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task CorrelationId_IsIncludedInProblemDetails()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/service-types");
        request.Headers.Add(CorrelationHeader, "support-case-77");

        var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        problem["correlationId"]!.GetValue<string>().ShouldBe("support-case-77");
    }
}

public class UnavailableDatabaseApiTests(UnreachableDatabaseApiFactory factory) : IClassFixture<UnreachableDatabaseApiFactory>
{
    [Fact]
    public async Task Readiness_Returns503WhileLivenessStaysHealthy()
    {
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        var ready = await client.GetAsync("/health/ready", ct);
        var live = await client.GetAsync("/health/live", ct);

        ready.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var body = JsonNode.Parse(await ready.Content.ReadAsStringAsync(ct))!;
        body["checks"]!["sqlserver"]!["status"]!.GetValue<string>().ShouldBe("Unhealthy");
        body.ToJsonString().ShouldNotContain("127.0.0.1");
        live.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
