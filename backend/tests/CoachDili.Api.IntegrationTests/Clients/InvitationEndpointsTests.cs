using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Auth.GetCurrentUser;
using CoachDili.Application.Clients.GetClientById;
using CoachDili.Domain.Clients;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Clients;

public sealed partial class InvitationEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _clients = "/api/trainer/clients";
    private const string _accept = "/api/auth/invitations/accept";
    private const string _email = "anna@example.com";
    private const string _password = "correct horse battery";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Theory]
    [InlineData("en", "Your invitation to CoachDili", "lang=en")]
    [InlineData("de", "Deine Einladung zu CoachDili", "lang=de")]
    public async Task Invite_NewClient_QueuesEmailInTheClientLanguageAndMarksItPending(string language, string subject, string langParameter)
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, language);

        var response = await trainer.Http.PostAsync($"{_clients}/{clientId}/invite", content: null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var email = (await GetQueuedEmailsAsync()).ShouldHaveSingleItem();
        email.To.ShouldBe(_email);
        email.Subject.ShouldBe(subject);
        email.TextBody.ShouldContain("Anna");
        var link = InvitationLink(email);
        link.ShouldStartWith("https://coachdili.test/invitation?userId=");
        link.ShouldEndWith(langParameter);

        var client = await GetClientAsync(trainer, clientId);
        client.InvitationStatus.ShouldBe(InvitationStatus.Pending);
        client.InvitedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Accept_WithTokenFromEmail_SignsInAndTheClientCanLogInLater()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "en");
        var (userId, token) = await InviteAsync(trainer, clientId);
        var anonymous = await CreateClientWithAntiforgeryAsync();

        var response = await AcceptAsync(anonymous, userId, token, _password);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        FindSetCookie(response, AuthenticationExtensions.CookieName).ShouldNotBeNull();
        var me = await anonymous.GetFromJsonAsync<CurrentUserDto>("/api/auth/me", CancellationToken);
        me.ShouldNotBeNull();
        me.UserId.ShouldBe(userId);
        me.ClientId.ShouldBe(clientId);
        me.Roles.ShouldBe([Roles.Client]);
        me.DisplayName.ShouldBe("Anna Muster");
        me.Language.ShouldBe("en");
        (await GetClientAsync(trainer, clientId)).InvitationStatus.ShouldBe(InvitationStatus.Accepted);
        (await LoginAsync(_email)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Accept_TokenOfAnEarlierInvitation_IsRejected()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer);
        var (userId, firstToken) = await InviteAsync(trainer, clientId);
        var (secondUserId, secondToken) = await InviteAsync(trainer, clientId);
        var anonymous = await CreateClientWithAntiforgeryAsync();

        secondUserId.ShouldBe(userId);
        await ShouldBeInvalidTokenAsync(await AcceptAsync(anonymous, userId, firstToken, _password));
        (await AcceptAsync(anonymous, userId, secondToken, _password)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Accept_TokenUsedTwice_SecondAttemptIsRejected()
    {
        var trainer = await SignInAsTrainerAsync();
        var (userId, token) = await InviteAsync(trainer, await CreateClientAsync(trainer));
        await AcceptAsync(await CreateClientWithAntiforgeryAsync(), userId, token, _password);

        await ShouldBeInvalidTokenAsync(await AcceptAsync(await CreateClientWithAntiforgeryAsync(), userId, token, "another long password"));
    }

    [Fact]
    public async Task Accept_TooShortPassword_Returns400AndTheLinkStaysUsable()
    {
        var trainer = await SignInAsTrainerAsync();
        var (userId, token) = await InviteAsync(trainer, await CreateClientAsync(trainer));
        var anonymous = await CreateClientWithAntiforgeryAsync();

        var response = await AcceptAsync(anonymous, userId, token, "short");

        (await ShouldBeValidationProblemAsync(response)).GetProperty("password")[0].GetString().ShouldBe("Auth.PasswordTooShort");
        (await LoginAsync(_email, "short")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await AcceptAsync(anonymous, userId, token, _password)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData("not-a-token")]
    [InlineData("AAAA")]
    public async Task Accept_InvalidToken_Returns400(string token)
    {
        var trainer = await SignInAsTrainerAsync();
        var (userId, _) = await InviteAsync(trainer, await CreateClientAsync(trainer));

        await ShouldBeInvalidTokenAsync(await AcceptAsync(await CreateClientWithAntiforgeryAsync(), userId, token, _password));
    }

    [Fact]
    public async Task Accept_UnknownUser_Returns400InvalidToken() =>
        await ShouldBeInvalidTokenAsync(await AcceptAsync(await CreateClientWithAntiforgeryAsync(), Guid.NewGuid(), "token", _password));

    [Fact]
    public async Task Accept_MissingFields_Returns400WithCodes()
    {
        var response = await AcceptAsync(await CreateClientWithAntiforgeryAsync(), Guid.NewGuid(), "", "");

        var errors = await ShouldBeValidationProblemAsync(response);
        errors.GetProperty("token")[0].GetString().ShouldBe("Auth.TokenRequired");
        errors.GetProperty("password")[0].GetString().ShouldBe("Auth.PasswordRequired");
    }

    [Fact]
    public async Task Accept_ArchivedClient_IsRejected()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer);
        var (userId, token) = await InviteAsync(trainer, clientId);
        await trainer.Http.PostAsync($"{_clients}/{clientId}/archive", content: null, CancellationToken);

        await ShouldBeInvalidTokenAsync(await AcceptAsync(await CreateClientWithAntiforgeryAsync(), userId, token, _password));
    }

    [Fact]
    public async Task Invite_AcceptedInvitation_Returns409()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateAcceptedClientAsync(trainer);

        var response = await trainer.Http.PostAsync($"{_clients}/{clientId}/invite", content: null, CancellationToken);

        await ShouldBeConflictAsync(response, "Clients.InvitationAlreadyAccepted");
    }

    [Fact]
    public async Task Invite_ArchivedClient_Returns409()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer);
        await trainer.Http.PostAsync($"{_clients}/{clientId}/archive", content: null, CancellationToken);

        var response = await trainer.Http.PostAsync($"{_clients}/{clientId}/invite", content: null, CancellationToken);

        await ShouldBeConflictAsync(response, "Clients.Archived");
        (await GetQueuedEmailsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Invite_EmailOfAnotherAccount_Returns409WithoutCreatingAUser()
    {
        await CreateUserAsync(_email, Roles.Trainer, _password);
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer);

        var response = await trainer.Http.PostAsync($"{_clients}/{clientId}/invite", content: null, CancellationToken);

        await ShouldBeConflictAsync(response, "Clients.EmailUsedByAnotherAccount");
        (await GetClientAsync(trainer, clientId)).InvitationStatus.ShouldBe(InvitationStatus.NotInvited);
    }

    [Fact]
    public async Task Invite_AfterEmailChange_SendsToTheNewAddressAndItBecomesTheLogin()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer);
        await InviteAsync(trainer, clientId);
        await UpdateEmailAsync(trainer, clientId, "new@example.com");
        await ClearOutboxAsync();

        var (userId, token) = await InviteAsync(trainer, clientId);

        (await GetQueuedEmailsAsync()).ShouldHaveSingleItem().To.ShouldBe("new@example.com");
        await AcceptAsync(await CreateClientWithAntiforgeryAsync(), userId, token, _password);
        (await LoginAsync("new@example.com")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Update_EmailOfAcceptedClient_ChangesTheLoginEmail()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateAcceptedClientAsync(trainer);

        await UpdateEmailAsync(trainer, clientId, "renamed@example.com");

        (await LoginAsync(_email)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await LoginAsync("renamed@example.com")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Update_EmailOfAnotherAccount_Returns409()
    {
        await CreateUserAsync("trainer@example.com", Roles.Trainer, _password);
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateAcceptedClientAsync(trainer);

        var response = await trainer.Http.PutAsJsonAsync(
            $"{_clients}/{clientId}", new UpdateClientRequest("Anna", "Muster", "trainer@example.com", null, null, "de", null), CancellationToken);

        await ShouldBeConflictAsync(response, "Clients.EmailUsedByAnotherAccount");
        (await GetClientAsync(trainer, clientId)).Email.ShouldBe(_email);
        (await LoginAsync(_email)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Archive_BlocksTheLoginEvenAfterAPasswordResetAndReactivateUnblocksIt()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateAcceptedClientAsync(trainer);

        await trainer.Http.PostAsync($"{_clients}/{clientId}/archive", content: null, CancellationToken);

        var blocked = await LoginAsync(_email);
        blocked.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await blocked.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString().ShouldBe("Auth.InvalidCredentials");

        await ResetPasswordAsync(_email, "a brand new passphrase");
        (await LoginAsync(_email, "a brand new passphrase")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        await trainer.Http.PostAsync($"{_clients}/{clientId}/reactivate", content: null, CancellationToken);
        (await LoginAsync(_email, "a brand new passphrase")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<Guid> CreateClientAsync(TestUser trainer, string language = "de")
    {
        var response = await trainer.Http.PostAsJsonAsync(
            _clients, new CreateClientRequest("Anna", "Muster", _email, null, null, language, null), CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private async Task<Guid> CreateAcceptedClientAsync(TestUser trainer)
    {
        var clientId = await CreateClientAsync(trainer);
        var (userId, token) = await InviteAsync(trainer, clientId);
        (await AcceptAsync(await CreateClientWithAntiforgeryAsync(), userId, token, _password)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return clientId;
    }

    private async Task<(Guid UserId, string Token)> InviteAsync(TestUser trainer, Guid clientId)
    {
        (await trainer.Http.PostAsync($"{_clients}/{clientId}/invite", content: null, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var match = LinkParameters().Match(InvitationLink((await GetQueuedEmailsAsync()).Last()));
        return (Guid.Parse(match.Groups["userId"].Value), Uri.UnescapeDataString(match.Groups["token"].Value));
    }

    private static async Task UpdateEmailAsync(TestUser trainer, Guid clientId, string email)
    {
        var response = await trainer.Http.PutAsJsonAsync(
            $"{_clients}/{clientId}", new UpdateClientRequest("Anna", "Muster", email, null, null, "de", null), CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<ClientDetailsDto> GetClientAsync(TestUser trainer, Guid clientId) =>
        (await trainer.Http.GetFromJsonAsync<ClientDetailsDto>($"{_clients}/{clientId}", _json, CancellationToken)).ShouldNotBeNull();

    private static Task<HttpResponseMessage> AcceptAsync(HttpClient client, Guid userId, string token, string password) =>
        client.PostAsJsonAsync(_accept, new { userId, token, password }, CancellationToken);

    private async Task<HttpResponseMessage> LoginAsync(string email, string password = _password) =>
        await (await CreateClientWithAntiforgeryAsync())
            .PostAsJsonAsync("/api/auth/login", new { email, password, rememberMe = false }, CancellationToken);

    private async Task ResetPasswordAsync(string email, string newPassword)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var reset = (await identity.GeneratePasswordResetTokenAsync(email, CancellationToken)).ShouldNotBeNull();
        (await identity.ResetPasswordAsync(email, reset.Token, newPassword, CancellationToken)).IsSuccess.ShouldBeTrue();
    }

    private async Task<HttpClient> CreateClientWithAntiforgeryAsync()
    {
        var client = CreateHttpsClient();
        SetAntiforgeryHeader(client, await GetAntiforgeryTokenAsync(client));
        return client;
    }

    private async Task<List<EmailPayload>> GetQueuedEmailsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var payloads = await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutboxMessages
            .OrderBy(m => m.CreatedAt)
            .Select(m => m.Payload)
            .ToListAsync(CancellationToken);
        return [.. payloads.Select(p => JsonSerializer.Deserialize<EmailPayload>(p)!)];
    }

    private async Task ClearOutboxAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutboxMessages.ExecuteDeleteAsync(CancellationToken);
    }

    private static string InvitationLink(EmailPayload email) => InvitationLinkPattern().Match(email.TextBody).Value;

    private static async Task ShouldBeInvalidTokenAsync(HttpResponseMessage response) =>
        (await ShouldBeValidationProblemAsync(response)).GetProperty("token")[0].GetString().ShouldBe("Auth.InvalidToken");

    private static async Task<JsonElement> ShouldBeValidationProblemAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        problem.GetProperty("code").GetString().ShouldBe("Common.ValidationFailed");
        return problem.GetProperty("errors");
    }

    private static async Task ShouldBeConflictAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString().ShouldBe(code);
    }

    [GeneratedRegex(@"https://coachdili\.test/invitation\?\S+")]
    private static partial Regex InvitationLinkPattern();

    [GeneratedRegex("userId=(?<userId>[^&]+)&token=(?<token>[^&]+)")]
    private static partial Regex LinkParameters();
}
