using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.Endpoints;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Auth.GetCurrentUser;
using CoachDili.Application.Me.GetMyProfile;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Me;

public sealed class ProfileEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _profile = "/api/me/profile";

    [Fact]
    public async Task Get_SignedInClient_ReturnsTheOwnProfileWithoutTrainerNotes()
    {
        var clientId = await CreateClientAsync();
        var client = await SignInAsClientAsync(clientId);

        var response = await client.Http.GetAsync(_profile, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync(CancellationToken);
        json.ShouldNotContain("Knee", Case.Insensitive);
        JsonSerializer.Deserialize<MyProfileDto>(json, JsonSerializerOptions.Web)
            .ShouldBe(new MyProfileDto("Anna", "Muster", "anna@example.com", "+41791234567", "de"));
    }

    [Fact]
    public async Task Put_ValidRequest_UpdatesPhoneAndLanguage()
    {
        var clientId = await CreateClientAsync();
        var client = await SignInAsClientAsync(clientId);

        var response = await client.Http.PutAsJsonAsync(_profile, new UpdateMyProfileRequest(" 079 999 88 77 ", "en"), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var profile = await client.Http.GetFromJsonAsync<MyProfileDto>(_profile, CancellationToken);
        profile.ShouldNotBeNull();
        profile.Phone.ShouldBe("079 999 88 77");
        profile.PreferredLanguage.ShouldBe("en");
        (await client.Http.GetFromJsonAsync<CurrentUserDto>("/api/auth/me", CancellationToken))!.Language.ShouldBe("en");
    }

    [Fact]
    public async Task Put_EmptyPhone_RemovesIt()
    {
        var client = await SignInAsClientAsync(await CreateClientAsync());

        await client.Http.PutAsJsonAsync(_profile, new UpdateMyProfileRequest(null, "de"), CancellationToken);

        (await client.Http.GetFromJsonAsync<MyProfileDto>(_profile, CancellationToken))!.Phone.ShouldBeNull();
    }

    [Theory]
    [InlineData("call me", "de", "phone", "Clients.PhoneInvalid")]
    [InlineData(null, "fr", "preferredLanguage", "Clients.LanguageInvalid")]
    [InlineData(null, "", "preferredLanguage", "Clients.LanguageInvalid")]
    public async Task Put_InvalidInput_Returns400(string? phone, string language, string field, string code)
    {
        var client = await SignInAsClientAsync(await CreateClientAsync());

        var response = await client.Http.PutAsJsonAsync(_profile, new UpdateMyProfileRequest(phone, language), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("errors");
        errors.GetProperty(field)[0].GetString().ShouldBe(code);
    }

    [Fact]
    public async Task Endpoints_ClientWithoutClientRecord_Return404()
    {
        var client = await SignInAsClientAsync(Guid.NewGuid());

        (await client.Http.GetAsync(_profile, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var put = await client.Http.PutAsJsonAsync(_profile, new UpdateMyProfileRequest(null, "de"), CancellationToken);
        put.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Endpoints_OnlyServeTheOwnProfile()
    {
        var own = await CreateClientAsync();
        var other = await CreateClientAsync("other@example.com");
        var client = await SignInAsClientAsync(own);

        await client.Http.PutAsJsonAsync(_profile, new UpdateMyProfileRequest("079 111 11 11", "en"), CancellationToken);

        await using var scope = Factory.Services.CreateAsyncScope();
        var otherClient = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Clients
            .AsNoTracking()
            .SingleAsync(c => c.Id == ClientId.From(other), CancellationToken);
        otherClient.Phone.ShouldBe("+41791234567");
        otherClient.PreferredLanguage.ShouldBe(Language.De);
    }

    [Fact]
    public async Task Endpoints_RequireTheClientRole()
    {
        var anonymous = CreateHttpsClient();
        (await anonymous.GetAsync(_profile, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var trainer = await SignInAsTrainerAsync();
        (await trainer.Http.GetAsync(_profile, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var put = await trainer.Http.PutAsJsonAsync(_profile, new UpdateMyProfileRequest(null, "de"), CancellationToken);
        put.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<Guid> CreateClientAsync(string email = "anna@example.com")
    {
        var client = Client.Create("Anna", "Muster", email, "+41791234567", null, Language.De, "Knee", new DateOnly(2026, 12, 4)).Value;
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Clients.Add(client);
        await db.SaveChangesAsync(CancellationToken);
        return client.Id.Value;
    }
}
