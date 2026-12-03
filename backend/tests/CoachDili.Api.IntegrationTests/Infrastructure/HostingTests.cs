using System.Net;
using CoachDili.Api.IntegrationTests.TestUtilities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Infrastructure;

/// <summary>Environment-specific hosting: OpenAPI/Scalar in Development, SPA from wwwroot.</summary>
public sealed class HostingTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task OpenApiAndScalar_InDevelopment_AreServedAnonymously()
    {
        await using var development = Factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        var client = development.CreateClient();

        var document = await client.GetStringAsync("/openapi/v1.json", CancellationToken);
        var scalar = await client.GetAsync("/scalar", CancellationToken);

        document.ShouldContain("\"/health\"");
        document.ShouldContain("GetHealth");
        scalar.StatusCode.ShouldBe(HttpStatusCode.OK);
        scalar.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
    }

    [Fact]
    public async Task OpenApi_OutsideDevelopment_IsNotExposed()
    {
        var response = await Factory.CreateClient().GetAsync("/openapi/v1.json", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SpaHosting_ServesIndexForDeepLinksAndAssetsButNotForUnknownApiRoutes()
    {
        var webRoot = Directory.CreateTempSubdirectory("coachdili-wwwroot-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(webRoot.FullName, "index.html"), "<!doctype html><title>CoachDili</title>", CancellationToken);
            Directory.CreateDirectory(Path.Combine(webRoot.FullName, "assets"));
            await File.WriteAllTextAsync(Path.Combine(webRoot.FullName, "assets", "app-3f2a1c.js"), "console.log(1);", CancellationToken);
            await using var spa = Factory.WithWebHostBuilder(builder => builder.UseWebRoot(webRoot.FullName));
            var client = spa.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

            var deepLink = await client.GetAsync("/trainer/clients/42", CancellationToken);
            var asset = await client.GetAsync("/assets/app-3f2a1c.js", CancellationToken);
            var unknownApi = await client.GetAsync("/api/does-not-exist", CancellationToken);

            deepLink.StatusCode.ShouldBe(HttpStatusCode.OK);
            deepLink.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
            (await deepLink.Content.ReadAsStringAsync(CancellationToken)).ShouldContain("<title>CoachDili</title>");
            deepLink.Headers.CacheControl?.NoCache.ShouldBeTrue();

            asset.StatusCode.ShouldBe(HttpStatusCode.OK);
            asset.Headers.CacheControl?.ToString().ShouldContain("immutable");

            unknownApi.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            unknownApi.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        }
        finally
        {
            webRoot.Delete(recursive: true);
        }
    }
}
