using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace HealthAuthorizations.IntegrationTests.Api;

/// <summary>HTTP contract: status codes, headers and problem details of the endpoints.</summary>
public class AuthorizationApiTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string BaseUrl = "/api/v1/authorizations";
    private HttpClient _client = null!;

    /// <summary>The supervisor can perform every operation; permissions are covered in SecurityApiTests.</summary>
    public async ValueTask InitializeAsync() =>
        _client = await factory.CreateClientAsAsync(ApiFactory.SupervisorUser);

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Yesterday =>
        DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Post_Returns201WithLocationAndETag()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, Body(), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.ETag.ShouldNotBeNull();
        var json = await ReadAsync(response);
        response.Headers.Location!.AbsolutePath.ShouldBe($"{BaseUrl}/{json["id"]}");
        json["status"]!.GetValue<string>().ShouldBe("Active");
        json["totalInsurerAmount"]!.GetValue<decimal>().ShouldBe(700m);
        json["totalAffiliateAmount"]!.GetValue<decimal>().ShouldBe(300m);
    }

    [Fact]
    public async Task Post_RepeatedWithIdempotencyKey_ReplaysTheOriginal()
    {
        var key = Guid.NewGuid().ToString();

        var first = await PostAsync(Body(), key);
        var second = await PostAsync(Body(), key);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.Headers.GetValues("Idempotent-Replayed").ShouldHaveSingleItem().ShouldBe("true");
        (await ReadAsync(second))["id"]!.GetValue<long>().ShouldBe((await ReadAsync(first))["id"]!.GetValue<long>());
    }

    [Fact]
    public async Task Post_InvalidBody_Returns400WithFieldErrors()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, Body(amount: -5m), Ct);

        var problem = await ProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        problem["errors"]!["services[0].claimedAmount"].ShouldNotBeNull();
    }

    [Fact]
    public async Task Post_MalformedJson_Returns400()
    {
        using var content = new StringContent("{ not json", Encoding.UTF8, "application/json");

        await ProblemAsync(await _client.PostAsync(BaseUrl, content, Ct), HttpStatusCode.BadRequest, "BAD_REQUEST");
    }

    [Fact]
    public async Task Post_MissingRequiredField_Returns400InsteadOfAssumingZero()
    {
        var body = new { providerId = 7, authorizationDate = Yesterday, services = Array.Empty<object>() };

        var response = await _client.PostAsJsonAsync(BaseUrl, body, Ct);

        await ProblemAsync(response, HttpStatusCode.BadRequest, "BAD_REQUEST");
    }

    [Fact]
    public async Task Post_BusinessRuleViolation_Returns422WithCode()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, Body(affiliateId: 20), Ct);

        await ProblemAsync(response, HttpStatusCode.UnprocessableEntity, "INACTIVE_AFFILIATE");
    }

    [Fact]
    public async Task Get_ReturnsETagAndHonorsIfNoneMatch()
    {
        var created = await CreateAsync();

        var response = await _client.GetAsync($"{BaseUrl}/{created.Id}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.ShouldBe(created.ETag);

        using var conditional = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/{created.Id}");
        conditional.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(created.ETag));
        (await _client.SendAsync(conditional, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Get_Missing_Returns404() =>
        await ProblemAsync(await _client.GetAsync($"{BaseUrl}/{long.MaxValue}", Ct), HttpStatusCode.NotFound, "NOT_FOUND");

    [Fact]
    public async Task Put_RequiresIfMatchAndRejectsOutdatedVersions()
    {
        var created = await CreateAsync();

        var withoutVersion = await _client.PutAsJsonAsync($"{BaseUrl}/{created.Id}", Body(), Ct);
        await ProblemAsync(withoutVersion, (HttpStatusCode)428, "PRECONDITION_REQUIRED");

        var updated = await SendWithIfMatchAsync(HttpMethod.Put, $"{BaseUrl}/{created.Id}", Body(amount: 500m), created.ETag);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.Headers.ETag!.Tag.ShouldNotBe(created.ETag);
        (await ReadAsync(updated))["totalClaimedAmount"]!.GetValue<decimal>().ShouldBe(500m);

        var outdated = await SendWithIfMatchAsync(HttpMethod.Put, $"{BaseUrl}/{created.Id}", Body(), created.ETag);
        await ProblemAsync(outdated, HttpStatusCode.PreconditionFailed, "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task Patch_DeactivatesAndThenUpdatesAreRejected()
    {
        var created = await CreateAsync();

        var deactivated = await SendWithIfMatchAsync(
            HttpMethod.Patch, $"{BaseUrl}/{created.Id}/status", new { status = "Inactive", reason = "Duplicada" }, created.ETag);
        deactivated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(deactivated))["status"]!.GetValue<string>().ShouldBe("Inactive");

        var update = await SendWithIfMatchAsync(
            HttpMethod.Put, $"{BaseUrl}/{created.Id}", Body(), deactivated.Headers.ETag!.Tag);
        await ProblemAsync(update, HttpStatusCode.Conflict, "INACTIVE_AUTHORIZATION");
    }

    [Fact]
    public async Task List_PaginatesWithTheCursor()
    {
        await CreateAsync();
        await CreateAsync();

        var first = await ReadAsync(await _client.GetAsync($"{BaseUrl}?pageSize=1&status=Active", Ct));
        var cursor = first["nextCursor"]!.GetValue<string>();
        var second = await ReadAsync(await _client.GetAsync($"{BaseUrl}?pageSize=1&status=Active&cursor={cursor}", Ct));

        first["items"]!.AsArray().Count.ShouldBe(1);
        second["items"]![0]!["id"]!.GetValue<long>().ShouldNotBe(first["items"]![0]!["id"]!.GetValue<long>());
    }

    [Fact]
    public async Task List_InvalidCursor_Returns400() =>
        await ProblemAsync(await _client.GetAsync($"{BaseUrl}?cursor=invalid", Ct), HttpStatusCode.BadRequest, "VALIDATION_FAILED");

    [Theory]
    [InlineData("/api/v1/service-types?onlyActive=true")]
    [InlineData("/api/v1/provider-types")]
    [InlineData("/api/v1/intermediaries")]
    [InlineData("/api/v1/policyholders")]
    [InlineData("/api/v1/providers?providerTypeId=3")]
    [InlineData("/api/v1/affiliates?search=AF&pageSize=5")]
    [InlineData("/api/v1/cost-sharing-policies")]
    [InlineData("/openapi/v1.json")]
    public async Task ReadEndpoints_Return200(string url)
    {
        var response = await _client.GetAsync(url, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnsupportedVersion_IsNotServed() =>
        (await _client.GetAsync("/api/v2/service-types", Ct)).IsSuccessStatusCode.ShouldBeFalse();

    private static object Body(int affiliateId = 3, decimal amount = 1000m) => new
    {
        affiliateId,
        providerId = 7,
        authorizationDate = Yesterday,
        diagnosis = "Control",
        services = new[] { new { serviceTypeId = 1, description = "Consulta general", claimedAmount = amount } },
    };

    private async Task<HttpResponseMessage> PostAsync(object body, string idempotencyKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl) { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return await _client.SendAsync(request, Ct);
    }

    private async Task<HttpResponseMessage> SendWithIfMatchAsync(HttpMethod method, string url, object body, string etag)
    {
        using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue(etag));
        return await _client.SendAsync(request, Ct);
    }

    private async Task<(long Id, string ETag)> CreateAsync()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, Body(), Ct);
        response.EnsureSuccessStatusCode();
        return ((await ReadAsync(response))["id"]!.GetValue<long>(), response.Headers.ETag!.Tag);
    }

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;

    private static async Task<JsonNode> ProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var problem = await ReadAsync(response);
        problem["code"]!.GetValue<string>().ShouldBe(code);
        problem["traceId"].ShouldNotBeNull();
        problem["detail"]!.GetValue<string>().ShouldNotBeNullOrWhiteSpace();
        return problem;
    }
}
