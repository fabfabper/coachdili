using System.Net;
using System.Net.Http.Json;
using CoachDili.Api.Endpoints;
using CoachDili.Api.IntegrationTests.TestUtilities;
using Shouldly;

namespace CoachDili.Api.IntegrationTests;

public sealed class HealthEndpointsTests(ApiFactory factory)
{
    [Fact]
    public async Task GetHealth_Anonymous_ReturnsHealthy()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        body.ShouldBe(new HealthResponse("healthy"));
    }
}
