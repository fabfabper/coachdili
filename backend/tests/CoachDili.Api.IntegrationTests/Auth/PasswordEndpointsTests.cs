using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Identity;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Auth;

public sealed partial class PasswordEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _email = "anna@test.local";
    private const string _password = "correct horse battery";
    private const string _newPassword = "a brand new passphrase";

    [Theory]
    [InlineData("en", "Reset your password", "lang=en")]
    [InlineData("de", "Passwort zurücksetzen", "lang=de")]
    [InlineData(null, "Passwort zurücksetzen", "lang=de")]
    public async Task Forgot_ConfirmedAccount_Returns202AndQueuesResetEmailInTheRequestedLanguage(
        string? language, string subject, string langParameter)
    {
        await CreateUserAsync(_email, Roles.Client, _password);

        var response = await ForgotAsync(await CreateClientWithAntiforgeryAsync(), "  ANNA@test.local ", language);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var email = (await GetQueuedEmailsAsync()).ShouldHaveSingleItem();
        email.To.ShouldBe(_email);
        email.Subject.ShouldBe(subject);
        ResetLink(email).ShouldStartWith("https://coachdili.test/reset-password?email=anna%40test.local&token=");
        ResetLink(email).ShouldEndWith(langParameter);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Forgot_UnknownEmailOrUnacceptedInvitation_Returns202WithoutEmail(bool userExistsUnconfirmed)
    {
        if (userExistsUnconfirmed)
        {
            await CreateUserAsync(_email, Roles.Client, emailConfirmed: false);
        }

        var response = await ForgotAsync(await CreateClientWithAntiforgeryAsync(), _email);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await GetQueuedEmailsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Forgot_MissingEmail_Returns400()
    {
        var response = await ForgotAsync(await CreateClientWithAntiforgeryAsync(), "");

        (await ShouldBeValidationProblemAsync(response)).GetProperty("email")[0].GetString().ShouldBe("Email.Required");
    }

    [Fact]
    public async Task Reset_WithTokenFromEmail_SetsNewPasswordAndLiftsLockout()
    {
        var userId = await CreateUserAsync(_email, Roles.Client, _password);
        await LockOutAsync(userId);
        var client = await CreateClientWithAntiforgeryAsync();
        await ForgotAsync(client, _email);
        var token = TokenFromLink(ResetLink((await GetQueuedEmailsAsync()).Single()));

        var reset = await ResetAsync(client, _email, token, _newPassword);

        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LoginAsync(await CreateClientWithAntiforgeryAsync(), _password)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await LoginAsync(await CreateClientWithAntiforgeryAsync(), _newPassword)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Reset_TokenUsedTwice_SecondAttemptReturnsInvalidToken()
    {
        await CreateUserAsync(_email, Roles.Client, _password);
        var client = await CreateClientWithAntiforgeryAsync();
        await ForgotAsync(client, _email);
        var token = TokenFromLink(ResetLink((await GetQueuedEmailsAsync()).Single()));
        (await ResetAsync(client, _email, token, _newPassword)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var second = await ResetAsync(client, _email, token, "yet another passphrase");

        (await ShouldBeValidationProblemAsync(second)).GetProperty("token")[0].GetString().ShouldBe("Auth.InvalidToken");
    }

    [Theory]
    [InlineData("not-a-real-token")]
    [InlineData("%%%")]
    public async Task Reset_InvalidToken_Returns400InvalidToken(string token)
    {
        await CreateUserAsync(_email, Roles.Client, _password);

        var response = await ResetAsync(await CreateClientWithAntiforgeryAsync(), _email, token, _newPassword);

        (await ShouldBeValidationProblemAsync(response)).GetProperty("token")[0].GetString().ShouldBe("Auth.InvalidToken");
    }

    [Fact]
    public async Task Reset_UnknownEmail_Returns400InvalidToken()
    {
        var response = await ResetAsync(await CreateClientWithAntiforgeryAsync(), "nobody@test.local", "dG9rZW4", _newPassword);

        (await ShouldBeValidationProblemAsync(response)).GetProperty("token")[0].GetString().ShouldBe("Auth.InvalidToken");
    }

    [Fact]
    public async Task Reset_PasswordTooShort_Returns400AndKeepsOldPassword()
    {
        await CreateUserAsync(_email, Roles.Client, _password);
        var client = await CreateClientWithAntiforgeryAsync();
        await ForgotAsync(client, _email);
        var token = TokenFromLink(ResetLink((await GetQueuedEmailsAsync()).Single()));

        var response = await ResetAsync(client, _email, token, "short");

        (await ShouldBeValidationProblemAsync(response)).GetProperty("newPassword")[0].GetString().ShouldBe("Auth.PasswordTooShort");
        (await LoginAsync(await CreateClientWithAntiforgeryAsync(), _password)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Reset_MissingFields_Returns400WithCodes()
    {
        var response = await ResetAsync(await CreateClientWithAntiforgeryAsync(), "", "", "");

        var errors = await ShouldBeValidationProblemAsync(response);
        errors.GetProperty("email")[0].GetString().ShouldBe("Email.Required");
        errors.GetProperty("token")[0].GetString().ShouldBe("Auth.TokenRequired");
        errors.GetProperty("newPassword")[0].GetString().ShouldBe("Auth.NewPasswordRequired");
    }

    [Fact]
    public async Task Change_CorrectCurrentPassword_ChangesItAndKeepsTheSessionSignedIn()
    {
        await CreateUserAsync(_email, Roles.Client, _password);
        var client = await CreateClientWithAntiforgeryAsync();
        await LoginAsync(client, _password);
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));

        var change = await ChangeAsync(client, _password, _newPassword);

        change.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        FindSetCookie(change, AuthenticationExtensions.CookieName).ShouldNotBeNull();
        (await client.GetAsync("/api/auth/me", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsync("/api/auth/logout", content: null, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LoginAsync(await CreateClientWithAntiforgeryAsync(), _newPassword)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Change_WrongCurrentPassword_Returns400()
    {
        await CreateUserAsync(_email, Roles.Client, _password);
        var client = await CreateClientWithAntiforgeryAsync();
        await LoginAsync(client, _password);
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));

        var response = await ChangeAsync(client, "wrong password!", _newPassword);

        (await ShouldBeValidationProblemAsync(response)).GetProperty("currentPassword")[0].GetString()
            .ShouldBe("Auth.CurrentPasswordIncorrect");
    }

    [Fact]
    public async Task Change_NewPasswordTooShortOrMissingFields_Returns400()
    {
        await CreateUserAsync(_email, Roles.Client, _password);
        var client = await CreateClientWithAntiforgeryAsync();
        await LoginAsync(client, _password);
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));

        var tooShort = await ChangeAsync(client, _password, "short");
        var missing = await ChangeAsync(client, "", "");

        (await ShouldBeValidationProblemAsync(tooShort)).GetProperty("newPassword")[0].GetString().ShouldBe("Auth.PasswordTooShort");
        var missingErrors = await ShouldBeValidationProblemAsync(missing);
        missingErrors.GetProperty("currentPassword")[0].GetString().ShouldBe("Auth.PasswordRequired");
        missingErrors.GetProperty("newPassword")[0].GetString().ShouldBe("Auth.NewPasswordRequired");
    }

    [Fact]
    public async Task Change_Anonymous_Returns401()
    {
        var response = await ChangeAsync(await CreateClientWithAntiforgeryAsync(), _password, _newPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/api/auth/password/forgot")]
    [InlineData("/api/auth/password/reset")]
    public async Task AnonymousPasswordEndpoints_AreRateLimited(string path)
    {
        await using var factory = CreateFactoryWithAuthRateLimit(permitLimit: 1);
        var client = CreateHttpsClient(factory);
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));
        var body = new { email = _email, token = "x", newPassword = _newPassword };

        await client.PostAsJsonAsync(path, body, CancellationToken);
        var rejected = await client.PostAsJsonAsync(path, body, CancellationToken);

        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private async Task<HttpClient> CreateClientWithAntiforgeryAsync()
    {
        var client = CreateHttpsClient();
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));
        return client;
    }

    private async Task LockOutAsync(Guid userId)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByIdAsync(userId.ToString()))!;
        await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddHours(1));
    }

    private async Task<List<EmailPayload>> GetQueuedEmailsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var payloads = await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutboxMessages
            .Select(m => m.Payload)
            .ToListAsync(CancellationToken);
        return [.. payloads.Select(p => JsonSerializer.Deserialize<EmailPayload>(p)!)];
    }

    private static string ResetLink(EmailPayload email) => ResetLinkPattern().Match(email.TextBody).Value;

    private static string TokenFromLink(string link) =>
        Uri.UnescapeDataString(TokenPattern().Match(link).Groups["token"].Value);

    private static Task<HttpResponseMessage> ForgotAsync(HttpClient client, string email, string? language = null) =>
        client.PostAsJsonAsync("/api/auth/password/forgot", new { email, language }, CancellationToken);

    private static Task<HttpResponseMessage> ResetAsync(HttpClient client, string email, string token, string newPassword) =>
        client.PostAsJsonAsync("/api/auth/password/reset", new { email, token, newPassword }, CancellationToken);

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, string currentPassword, string newPassword) =>
        client.PostAsJsonAsync("/api/auth/password/change", new { currentPassword, newPassword }, CancellationToken);

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email = _email, password, rememberMe = false }, CancellationToken);

    private static async Task<JsonElement> ShouldBeValidationProblemAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken)).RootElement;
        problem.GetProperty("code").GetString().ShouldBe("Common.ValidationFailed");
        return problem.GetProperty("errors");
    }

    [GeneratedRegex(@"https://coachdili\.test/reset-password\?\S+")]
    private static partial Regex ResetLinkPattern();

    [GeneratedRegex("[?&]token=(?<token>[^&]+)")]
    private static partial Regex TokenPattern();
}
