using System.Globalization;
using System.Security.Claims;
using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.TestUtilities;

/// <summary>A signed-in user and an <see cref="HttpClient"/> that sends its auth cookie and XSRF header.</summary>
public sealed record TestUser(Guid UserId, HttpClient Http);

/// <summary>Resets the database before every test so tests never see each other's data.</summary>
public abstract class IntegrationTestBase(ApiFactory factory) : IAsyncLifetime
{
    protected ApiFactory Factory { get; } = factory;

    protected static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync() => await Factory.ResetDatabaseAsync();

    public virtual ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    // The auth and antiforgery cookies are __Host- cookies (Secure), so the client must use https.
    protected HttpClient CreateHttpsClient() => CreateHttpsClient(Factory);

    protected static HttpClient CreateHttpsClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    /// <summary>A separate host whose auth rate limit is <paramref name="permitLimit"/> (the shared host's limit is very high).</summary>
    protected WebApplicationFactory<Program> CreateFactoryWithAuthRateLimit(int permitLimit) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(
                [new("RateLimiting:AuthPermitLimit", permitLimit.ToString(CultureInfo.InvariantCulture))])));

    /// <param name="factory">Another host (e.g. with replaced services); defaults to the shared one.</param>
    protected Task<TestUser> SignInAsTrainerAsync(WebApplicationFactory<Program>? factory = null) =>
        SignInAsync(Roles.Trainer, clientId: null, factory ?? Factory);

    /// <param name="factory">Another host (e.g. with replaced services); defaults to the shared one.</param>
    protected Task<TestUser> SignInAsClientAsync(Guid clientId, WebApplicationFactory<Program>? factory = null) =>
        SignInAsync(Roles.Client, clientId, factory ?? Factory);

    /// <summary>Calls <c>GET /api/auth/antiforgery</c> and returns the token from the <c>XSRF-TOKEN</c> cookie.</summary>
    protected static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/auth/antiforgery", CancellationToken);
        response.EnsureSuccessStatusCode();
        return GetCookieValue(response, AntiforgeryExtensions.RequestTokenCookieName).ShouldNotBeNull();
    }

    protected static void SetAntiforgeryHeader(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Remove(AntiforgeryExtensions.HeaderName);
        client.DefaultRequestHeaders.Add(AntiforgeryExtensions.HeaderName, token);
    }

    /// <summary>The raw <c>Set-Cookie</c> header for <paramref name="name"/>, or null.</summary>
    protected static string? FindSetCookie(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.SingleOrDefault(c => c.StartsWith(name + "=", StringComparison.Ordinal))
            : null;

    protected static string? GetCookieValue(HttpResponseMessage response, string name) =>
        FindSetCookie(response, name) is { } cookie
            ? Uri.UnescapeDataString(cookie[(name.Length + 1)..].Split(';')[0])
            : null;

    /// <summary>Creates a user directly via Identity. Without <paramref name="password"/> the user cannot log in.</summary>
    protected async Task<Guid> CreateUserAsync(
        string email,
        string role,
        string? password = null,
        Guid? clientId = null,
        bool emailConfirmed = true)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = emailConfirmed };
        var created = password is null ? await users.CreateAsync(user) : await users.CreateAsync(user, password);
        created.Succeeded.ShouldBeTrue();
        (await users.AddToRoleAsync(user, role)).Succeeded.ShouldBeTrue();
        if (clientId is { } id)
        {
            (await users.AddClaimAsync(user, new Claim(CoachDiliClaimTypes.ClientId, id.ToString()))).Succeeded.ShouldBeTrue();
        }

        return user.Id;
    }

    private async Task<TestUser> SignInAsync(string role, Guid? clientId, WebApplicationFactory<Program> factory)
    {
        var userId = await CreateUserAsync($"{role}-{Guid.NewGuid():N}@test.local", role, clientId: clientId);
        var client = CreateHttpsClient(factory);

        // Test-only shortcut that skips password hashing; the real login is covered by AuthEndpointsTests.
        var signIn = await client.PostAsync($"/test/sign-in/{userId}", content: null, CancellationToken);
        signIn.IsSuccessStatusCode.ShouldBeTrue();

        // The antiforgery token is bound to the signed-in identity, so fetch it after signing in.
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));
        return new TestUser(userId, client);
    }
}
