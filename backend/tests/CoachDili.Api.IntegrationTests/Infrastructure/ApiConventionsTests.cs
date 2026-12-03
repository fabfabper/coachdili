using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Infrastructure;

public sealed class ApiConventionsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Post_ApiWithoutAntiforgeryToken_Returns400WithCode()
    {
        var client = CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/test/echo", new { type = "Conflict" }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Common.AntiforgeryTokenInvalid");
    }

    [Fact]
    public async Task Post_ApiWithForgedAntiforgeryToken_Returns400()
    {
        var client = CreateHttpsClient();
        await GetAntiforgeryTokenAsync(client);
        client.DefaultRequestHeaders.Add(AntiforgeryExtensions.HeaderName, "forged");

        var response = await client.PostAsJsonAsync("/api/test/echo", new { type = "Conflict" }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Post_ApiWithAntiforgeryToken_SucceedsAndUsesStringEnums()
    {
        var client = CreateHttpsClient();
        client.DefaultRequestHeaders.Add(AntiforgeryExtensions.HeaderName, await GetAntiforgeryTokenAsync(client));

        var response = await client.PostAsJsonAsync("/api/test/echo", new { type = "Conflict" }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(CancellationToken)).ShouldBe("""{"type":"Conflict"}""");
    }

    [Fact]
    public async Task Post_Webhooks_DoesNotRequireAntiforgeryToken()
    {
        var response = await CreateHttpsClient().PostAsync("/api/webhooks/test", content: null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_EndpointWithoutAuthorizationMetadata_Returns401Problem()
    {
        var response = await CreateHttpsClient().GetAsync("/api/test/protected", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        response.Headers.Location.ShouldBeNull();
    }

    [Fact]
    public async Task Get_AuthRateLimitedEndpoint_Returns429ProblemOncePermitLimitIsExceeded()
    {
        var limits = Factory.Services.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
        var client = CreateHttpsClient();

        for (var i = 0; i < limits.AuthPermitLimit; i++)
        {
            (await client.GetAsync("/api/test/rate-limited", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var rejected = await client.GetAsync("/api/test/rate-limited", CancellationToken);

        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter.ShouldNotBeNull();
        (await ReadJsonAsync(rejected)).GetProperty("code").GetString().ShouldBe(ApiErrors.RateLimitedCode);
    }

    // The auth and antiforgery cookies are __Host- cookies (Secure), so the client must use https.
    private HttpClient CreateHttpsClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetFromJsonAsync<AntiforgeryTokenResponse>("/api/test/antiforgery-token", CancellationToken);
        return response!.Token;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken)).RootElement;
}
