using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Auth;

public sealed class AuthEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _email = "trainer@test.local";
    private const string _password = "correct horse battery";

    [Fact]
    public async Task Antiforgery_Anonymous_IssuesXsrfCookieReadableByTheSpa()
    {
        var response = await CreateHttpsClient().GetAsync("/api/auth/antiforgery", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cookie = FindSetCookie(response, AntiforgeryExtensions.RequestTokenCookieName).ShouldNotBeNull().ToUpperInvariant();
        cookie.ShouldNotContain("HTTPONLY");
        cookie.ShouldContain("SECURE");
        cookie.ShouldContain("SAMESITE=STRICT");
        cookie.ShouldContain("PATH=/");
    }

    [Fact]
    public async Task Login_ValidCredentials_SignsInAndMeReturnsTheUser()
    {
        var userId = await CreateUserAsync(_email, Roles.Trainer, _password);
        var client = await CreateClientWithAntiforgeryAsync();

        var login = await LoginAsync(client, _email, _password);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me", CancellationToken);

        login.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        FindSetCookie(login, AuthenticationExtensions.CookieName).ShouldNotBeNull();
        me.GetProperty("userId").GetGuid().ShouldBe(userId);
        me.GetProperty("email").GetString().ShouldBe(_email);
        me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe([Roles.Trainer]);
        me.GetProperty("clientId").ValueKind.ShouldBe(JsonValueKind.Null);
        me.GetProperty("displayName").GetString().ShouldBe(_email);
        me.GetProperty("language").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Login_EmailInDifferentCaseAndWithWhitespace_Succeeds()
    {
        await CreateUserAsync(_email, Roles.Trainer, _password);
        var client = await CreateClientWithAntiforgeryAsync();

        var login = await LoginAsync(client, "  TRAINER@Test.Local ", _password);

        login.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Login_RememberMe_ControlsWhetherTheCookieIsPersistent(bool rememberMe, bool expectPersistent)
    {
        await CreateUserAsync(_email, Roles.Trainer, _password);
        var client = await CreateClientWithAntiforgeryAsync();

        var login = await LoginAsync(client, _email, _password, rememberMe);

        var cookie = FindSetCookie(login, AuthenticationExtensions.CookieName).ShouldNotBeNull();
        cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase).ShouldBe(expectPersistent);
    }

    [Fact]
    public async Task Login_RefreshesTheXsrfTokenForTheSignedInUser()
    {
        await CreateUserAsync(_email, Roles.Trainer, _password);
        var client = await CreateClientWithAntiforgeryAsync();

        var login = await LoginAsync(client, _email, _password);
        var staleTokenLogout = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);
        SetAntiforgeryHeader(client, GetCookieValue(login, AntiforgeryExtensions.RequestTokenCookieName).ShouldNotBeNull());
        var logout = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);

        staleTokenLogout.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Logout_SignedIn_ClearsTheSessionAndIssuesAnAnonymousXsrfToken()
    {
        var trainer = await SignInAsTrainerAsync();

        var logout = await trainer.Http.PostAsync("/api/auth/logout", content: null, CancellationToken);
        var me = await trainer.Http.GetAsync("/api/auth/me", CancellationToken);

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        FindSetCookie(logout, AntiforgeryExtensions.RequestTokenCookieName).ShouldNotBeNull();
        me.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401WithGenericCode()
    {
        await CreateUserAsync(_email, Roles.Trainer, _password);
        var client = await CreateClientWithAntiforgeryAsync();

        var response = await LoginAsync(client, _email, "wrong password!");

        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");
        FindSetCookie(response, AuthenticationExtensions.CookieName).ShouldBeNull();
    }

    [Fact]
    public async Task Login_UnknownEmail_Returns401WithTheSameGenericCode()
    {
        var client = await CreateClientWithAntiforgeryAsync();

        var response = await LoginAsync(client, "nobody@test.local", _password);

        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");
    }

    [Fact]
    public async Task Login_EmailNotConfirmed_Returns401()
    {
        await CreateUserAsync(_email, Roles.Client, _password, emailConfirmed: false);
        var client = await CreateClientWithAntiforgeryAsync();

        var response = await LoginAsync(client, _email, _password);

        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("unconfirmed")]
    [InlineData("wrong-password")]
    public async Task Login_EveryFailurePath_VerifiesExactlyOnePasswordHash(string scenario)
    {
        // Equal hashing work on all paths keeps response times from revealing which emails have an account.
        var hasher = new CountingPasswordHasher();
        await using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IPasswordHasher<ApplicationUser>>(hasher)));
        if (scenario != "unknown")
        {
            await CreateUserAsync(_email, Roles.Client, _password, emailConfirmed: scenario != "unconfirmed");
        }

        var client = CreateHttpsClient(factory);
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));
        var password = scenario == "wrong-password" ? "wrong password!" : _password;

        var response = await LoginAsync(client, _email, password);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        hasher.Verifications.ShouldBe(1);
    }

    [Fact]
    public async Task Login_FifthFailedAttempt_LocksTheAccountEvenForTheCorrectPassword()
    {
        await CreateUserAsync(_email, Roles.Trainer, _password);
        var client = await CreateClientWithAntiforgeryAsync();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            (await LoginAsync(client, _email, "wrong password!")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var fifth = await LoginAsync(client, _email, "wrong password!");
        var correct = await LoginAsync(client, _email, _password);

        await ShouldBeProblemAsync(fifth, HttpStatusCode.Locked, "Auth.LockedOut");
        await ShouldBeProblemAsync(correct, HttpStatusCode.Locked, "Auth.LockedOut");
        FindSetCookie(correct, AuthenticationExtensions.CookieName).ShouldBeNull();
    }

    [Fact]
    public async Task Login_MissingEmailAndPassword_Returns400WithErrorCodes()
    {
        var client = await CreateClientWithAntiforgeryAsync();

        var response = await LoginAsync(client, "", "");

        var problem = await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "Common.ValidationFailed");
        var errors = problem.GetProperty("errors");
        errors.GetProperty("email").EnumerateArray().Select(e => e.GetString()).ShouldBe(["Email.Required"]);
        errors.GetProperty("password").EnumerateArray().Select(e => e.GetString()).ShouldBe(["Auth.PasswordRequired"]);
    }

    [Fact]
    public async Task Login_WithoutAntiforgeryToken_Returns400()
    {
        await CreateUserAsync(_email, Roles.Trainer, _password);

        var response = await LoginAsync(CreateHttpsClient(), _email, _password);

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "Common.AntiforgeryTokenInvalid");
    }

    [Fact]
    public async Task Login_ExceedingTheRateLimit_Returns429()
    {
        await using var factory = CreateFactoryWithAuthRateLimit(permitLimit: 2);
        var client = CreateHttpsClient(factory);
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));

        (await LoginAsync(client, _email, "wrong password!")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await LoginAsync(client, _email, "wrong password!")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var rejected = await LoginAsync(client, _email, "wrong password!");

        await ShouldBeProblemAsync(rejected, HttpStatusCode.TooManyRequests, ApiErrors.RateLimitedCode);
    }

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/auth/logout")]
    public async Task AuthenticatedEndpoints_Anonymous_Return401(string method, string path)
    {
        var client = await CreateClientWithAntiforgeryAsync();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_Client_ReturnsClientRoleAndClientId()
    {
        var clientId = Guid.NewGuid();
        var client = await SignInAsClientAsync(clientId);

        var me = await client.Http.GetFromJsonAsync<JsonElement>("/api/auth/me", CancellationToken);

        me.GetProperty("userId").GetGuid().ShouldBe(client.UserId);
        me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe([Roles.Client]);
        me.GetProperty("clientId").GetGuid().ShouldBe(clientId);
    }

    private async Task<HttpClient> CreateClientWithAntiforgeryAsync()
    {
        var client = CreateHttpsClient();
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));
        return client;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password, bool rememberMe = false) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password, rememberMe }, CancellationToken);

    private static async Task<JsonElement> ShouldBeProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken)).RootElement;
        problem.GetProperty("code").GetString().ShouldBe(code);
        return problem;
    }

    private sealed class CountingPasswordHasher : PasswordHasher<ApplicationUser>
    {
        private int _verifications;

        public int Verifications => _verifications;

        public override PasswordVerificationResult VerifyHashedPassword(ApplicationUser user, string hashedPassword, string providedPassword)
        {
            Interlocked.Increment(ref _verifications);
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
