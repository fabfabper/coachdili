using System.Net.Http.Json;
using System.Security.Claims;
using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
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
    protected HttpClient CreateHttpsClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    protected Task<TestUser> SignInAsTrainerAsync() => SignInAsync(Roles.Trainer, clientId: null);

    protected Task<TestUser> SignInAsClientAsync(Guid clientId) => SignInAsync(Roles.Client, clientId);

    protected static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetFromJsonAsync<AntiforgeryTokenResponse>("/api/test/antiforgery-token", CancellationToken);
        return response!.Token;
    }

    private async Task<TestUser> SignInAsync(string role, Guid? clientId)
    {
        var userId = await CreateUserAsync(role, clientId);
        var client = CreateHttpsClient();

        var signIn = await client.PostAsync($"/test/sign-in/{userId}", content: null, CancellationToken);
        signIn.IsSuccessStatusCode.ShouldBeTrue();

        // The antiforgery token is bound to the signed-in identity, so fetch it after signing in.
        client.DefaultRequestHeaders.Add(AntiforgeryExtensions.HeaderName, await GetAntiforgeryTokenAsync(client));
        return new TestUser(userId, client);
    }

    private async Task<Guid> CreateUserAsync(string role, Guid? clientId)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"{role}-{Guid.NewGuid():N}@test.local";
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        (await users.CreateAsync(user)).Succeeded.ShouldBeTrue();
        (await users.AddToRoleAsync(user, role)).Succeeded.ShouldBeTrue();
        if (clientId is { } id)
        {
            var claim = new Claim(CoachDiliClaimTypes.ClientId, id.ToString());
            (await users.AddClaimAsync(user, claim)).Succeeded.ShouldBeTrue();
        }

        return user.Id;
    }
}
