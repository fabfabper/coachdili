using System.Net;
using System.Net.Http.Json;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Identity;

public sealed class AuthorizationTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory]
    [InlineData("/api/test/trainer-only")]
    [InlineData("/api/test/client-only")]
    [InlineData("/api/test/current-user")]
    public async Task Get_PolicyEndpointAnonymously_Returns401(string path)
    {
        var response = await CreateHttpsClient().GetAsync(path, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Fact]
    public async Task Get_TrainerPolicy_AllowsTrainerAndForbidsClient()
    {
        var trainer = await SignInAsTrainerAsync();
        var client = await SignInAsClientAsync(Guid.NewGuid());

        (await trainer.Http.GetAsync("/api/test/trainer-only", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var forbidden = await client.Http.GetAsync("/api/test/trainer-only", CancellationToken);

        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        forbidden.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        forbidden.Headers.Location.ShouldBeNull();
    }

    [Fact]
    public async Task Get_ClientPolicy_AllowsClientAndForbidsTrainer()
    {
        var trainer = await SignInAsTrainerAsync();
        var client = await SignInAsClientAsync(Guid.NewGuid());

        (await client.Http.GetAsync("/api/test/client-only", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await trainer.Http.GetAsync("/api/test/client-only", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CurrentUser_Trainer_IsTrainerWithoutClientId()
    {
        var trainer = await SignInAsTrainerAsync();

        var currentUser = await trainer.Http.GetFromJsonAsync<CurrentUserResponse>("/api/test/current-user", CancellationToken);

        currentUser.ShouldBe(new CurrentUserResponse(trainer.UserId, IsTrainer: true, ClientId: null));
    }

    [Fact]
    public async Task CurrentUser_Client_HasClientIdAndIsNotTrainer()
    {
        var clientId = Guid.NewGuid();
        var client = await SignInAsClientAsync(clientId);

        var currentUser = await client.Http.GetFromJsonAsync<CurrentUserResponse>("/api/test/current-user", CancellationToken);

        currentUser.ShouldBe(new CurrentUserResponse(client.UserId, IsTrainer: false, clientId));
    }

    [Fact]
    public async Task SignIn_IssuesHardenedAuthCookie()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.PostAsync($"/test/sign-in/{trainer.UserId}", content: null, CancellationToken);

        var cookie = response.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith(AuthenticationExtensions.CookieName + "=", StringComparison.Ordinal))
            .ToUpperInvariant();
        cookie.ShouldContain("SECURE");
        cookie.ShouldContain("HTTPONLY");
        cookie.ShouldContain("SAMESITE=STRICT");
        cookie.ShouldContain("PATH=/");
        cookie.ShouldNotContain("DOMAIN=");
    }
}
