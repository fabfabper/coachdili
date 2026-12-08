using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Clients.GetClientById;
using CoachDili.Application.Clients.GetClients;
using CoachDili.Application.Common;
using CoachDili.Domain.Clients;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Clients;

public sealed class ClientsEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _clients = "/api/trainer/clients";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public async Task Create_ValidRequest_Returns201AndTheClientCanBeRead()
    {
        var trainer = await SignInAsTrainerAsync();
        var request = NewClient("Anna.Muster@Example.com") with
        {
            Phone = "+41 79 123 45 67",
            DateOfBirth = new DateOnly(1990, 5, 17),
            TrainerNotes = "Knee",
        };

        var response = await trainer.Http.PostAsJsonAsync(_clients, request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
        response.Headers.Location.ShouldBe(new Uri($"{_clients}/{id}", UriKind.Relative));

        var client = await trainer.Http.GetFromJsonAsync<ClientDetailsDto>($"{_clients}/{id}", _json, CancellationToken);
        client.ShouldNotBeNull();
        client.ShouldBe(new ClientDetailsDto(
            id, "Anna", "Muster", "anna.muster@example.com", "+41 79 123 45 67", new DateOnly(1990, 5, 17), "de", "Knee",
            ClientStatus.Active, InvitationStatus.NotInvited, InvitedAt: null, client.CreatedAt, new MoneyDto(0m, "CHF")));
    }

    [Fact]
    public async Task Create_ExplicitLanguage_IsUsedInsteadOfThePracticeDefault()
    {
        var trainer = await SignInAsTrainerAsync();

        var id = await CreateAsync(trainer, NewClient("a@example.com") with { PreferredLanguage = "en" });

        (await GetAsync(trainer, id)).PreferredLanguage.ShouldBe("en");
    }

    [Fact]
    public async Task Create_InvalidFields_Returns400WithAnErrorPerField()
    {
        var trainer = await SignInAsTrainerAsync();
        var request = new CreateClientRequest(" ", "Muster", "not-an-email", "call me", null, "fr", null);

        var response = await trainer.Http.PostAsJsonAsync(_clients, request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        Codes(errors, "preferredLanguage").ShouldBe(["Clients.LanguageInvalid"]);

        var domainErrors = await trainer.Http.PostAsJsonAsync(_clients, request with { PreferredLanguage = null }, CancellationToken);
        domainErrors.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        errors = (await ReadJsonAsync(domainErrors)).GetProperty("errors");
        Codes(errors, "firstName").ShouldBe([ClientErrors.FirstNameRequired]);
        Codes(errors, "email").ShouldBe(["Email.Invalid"]);
        Codes(errors, "phone").ShouldBe([ClientErrors.PhoneInvalid]);
    }

    [Fact]
    public async Task Create_EmailUsedByAnotherClient_Returns409()
    {
        var trainer = await SignInAsTrainerAsync();
        var archived = await CreateAsync(trainer, NewClient("anna@example.com"));
        await PostAsync(trainer, $"{_clients}/{archived}/archive");

        var response = await trainer.Http.PostAsJsonAsync(_clients, NewClient("ANNA@example.com"), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Clients.EmailAlreadyInUse");
    }

    [Fact]
    public async Task GetById_UnknownClient_Returns404()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.GetAsync($"{_clients}/{Guid.NewGuid()}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Clients.NotFound");
    }

    [Fact]
    public async Task Update_ValidRequest_Returns204AndSavesAllFields()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, NewClient("anna@example.com") with { TrainerNotes = "Knee" });
        var request = new UpdateClientRequest("Bea", "Beispiel", "bea@example.com", "079 123 45 67", new DateOnly(1985, 1, 2), "en", null);

        var response = await trainer.Http.PutAsJsonAsync($"{_clients}/{id}", request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var client = await GetAsync(trainer, id);
        (client.FirstName, client.LastName, client.Email, client.Phone, client.DateOfBirth, client.PreferredLanguage, client.TrainerNotes)
            .ShouldBe(("Bea", "Beispiel", "bea@example.com", "079 123 45 67", new DateOnly(1985, 1, 2), "en", null));
    }

    [Fact]
    public async Task Update_EmailOfAnotherClient_Returns409AndKeepsTheOldEmail()
    {
        var trainer = await SignInAsTrainerAsync();
        await CreateAsync(trainer, NewClient("taken@example.com"));
        var id = await CreateAsync(trainer, NewClient("anna@example.com"));

        var response = await trainer.Http.PutAsJsonAsync($"{_clients}/{id}", UpdateOf(NewClient("Taken@example.com")), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await GetAsync(trainer, id)).Email.ShouldBe("anna@example.com");
    }

    [Fact]
    public async Task Update_OwnEmailInOtherCase_IsAllowed()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, NewClient("anna@example.com"));

        var response = await trainer.Http.PutAsJsonAsync($"{_clients}/{id}", UpdateOf(NewClient("ANNA@example.com")), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Update_MissingLanguage_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, NewClient("anna@example.com"));

        var response = await trainer.Http.PutAsJsonAsync($"{_clients}/{id}", UpdateOf(NewClient("anna@example.com")) with { PreferredLanguage = "" }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(response)).GetProperty("errors"), "preferredLanguage").ShouldBe(["Clients.LanguageInvalid"]);
    }

    [Theory]
    [InlineData("PUT", "")]
    [InlineData("POST", "/archive")]
    [InlineData("POST", "/reactivate")]
    [InlineData("POST", "/invite")]
    public async Task Commands_UnknownClient_Return404(string method, string suffix)
    {
        var trainer = await SignInAsTrainerAsync();
        using var request = new HttpRequestMessage(new HttpMethod(method), $"{_clients}/{Guid.NewGuid()}{suffix}")
        {
            Content = method == "PUT" ? JsonContent.Create(UpdateOf(NewClient("a@example.com"))) : null,
        };

        var response = await trainer.Http.SendAsync(request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ArchiveAndReactivate_ChangeTheStatusAndRejectRepeats()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, NewClient("anna@example.com"));

        (await PostAsync(trainer, $"{_clients}/{id}/archive")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(trainer, id)).Status.ShouldBe(ClientStatus.Archived);
        var again = await PostAsync(trainer, $"{_clients}/{id}/archive");
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync(again)).GetProperty("code").GetString().ShouldBe("Clients.AlreadyArchived");

        (await PostAsync(trainer, $"{_clients}/{id}/reactivate")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(trainer, id)).Status.ShouldBe(ClientStatus.Active);
        (await PostAsync(trainer, $"{_clients}/{id}/reactivate")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task List_FiltersByStatusAndSortsByName()
    {
        var trainer = await SignInAsTrainerAsync();
        await CreateAsync(trainer, NewClient("c@example.com", "Carla", "Zeller"));
        await CreateAsync(trainer, NewClient("a@example.com", "Anna", "Muster"));
        await CreateAsync(trainer, NewClient("b@example.com", "Bea", "Muster"));
        var archived = await CreateAsync(trainer, NewClient("d@example.com", "Dora", "Archiv"));
        await PostAsync(trainer, $"{_clients}/{archived}/archive");

        (await ListAsync(trainer, "")).Items.Select(c => c.Email).ShouldBe(["a@example.com", "b@example.com", "c@example.com"]);
        (await ListAsync(trainer, "?sort=-lastName")).Items.Select(c => c.Email).ShouldBe(["c@example.com", "b@example.com", "a@example.com"]);
        (await ListAsync(trainer, "?status=Archived")).Items.Select(c => c.Id).ShouldBe([archived]);
        (await ListAsync(trainer, "?status=All")).TotalCount.ShouldBe(4);
    }

    [Fact]
    public async Task List_SearchMatchesEveryTermCaseInsensitively()
    {
        var trainer = await SignInAsTrainerAsync();
        var anna = await CreateAsync(trainer, NewClient("anna@example.com", "Anna", "Muster") with { Phone = "079 111 22 33" });
        await CreateAsync(trainer, NewClient("bea@example.com", "Bea", "Muster"));
        await CreateAsync(trainer, NewClient("100%@example.com", "Percy", "Cent"));

        (await ListAsync(trainer, "?search=muster")).TotalCount.ShouldBe(2);
        (await ListAsync(trainer, "?search=ANNA%20muster")).Items.Select(c => c.Id).ShouldBe([anna]);
        (await ListAsync(trainer, "?search=111%2022")).Items.Select(c => c.Id).ShouldBe([anna]);
        (await ListAsync(trainer, "?search=%25")).Items.Select(c => c.Email).ShouldBe(["100%@example.com"]);
    }

    [Fact]
    public async Task List_PagesTheResult()
    {
        var trainer = await SignInAsTrainerAsync();
        foreach (var name in new[] { "A", "B", "C" })
        {
            await CreateAsync(trainer, NewClient($"{name}@example.com", name, name));
        }

        var page = await ListAsync(trainer, "?page=2&pageSize=2");

        page.Page.ShouldBe(2);
        page.PageSize.ShouldBe(2);
        page.TotalCount.ShouldBe(3);
        page.Items.Select(c => c.LastName).ShouldBe(["C"]);
    }

    [Theory]
    [InlineData("?pageSize=101", "pageSize", "Common.PageSizeInvalid")]
    [InlineData("?page=0", "page", "Common.PageInvalid")]
    [InlineData("?sort=email", "sort", "Common.SortInvalid")]
    public async Task List_InvalidParameters_Returns400(string queryString, string field, string code)
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.GetAsync(_clients + queryString, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(response)).GetProperty("errors"), field).ShouldBe([code]);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("GET", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("PUT", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/archive")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/reactivate")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/invite")]
    public async Task Endpoints_RequireTheTrainerRole(string method, string suffix)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method, suffix);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var client = await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await SendAsync(client.Http, method, suffix);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static CreateClientRequest NewClient(string email, string firstName = "Anna", string lastName = "Muster") =>
        new(firstName, lastName, email, null, null, null, null);

    private static UpdateClientRequest UpdateOf(CreateClientRequest request) =>
        new(request.FirstName, request.LastName, request.Email, request.Phone, request.DateOfBirth, request.PreferredLanguage ?? "de", request.TrainerNotes);

    private static async Task<Guid> CreateAsync(TestUser trainer, CreateClientRequest request)
    {
        var response = await trainer.Http.PostAsJsonAsync(_clients, request, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<ClientDetailsDto> GetAsync(TestUser trainer, Guid id) =>
        (await trainer.Http.GetFromJsonAsync<ClientDetailsDto>($"{_clients}/{id}", _json, CancellationToken)).ShouldNotBeNull();

    private static async Task<PagedList<ClientListItemDto>> ListAsync(TestUser trainer, string queryString) =>
        (await trainer.Http.GetFromJsonAsync<PagedList<ClientListItemDto>>(_clients + queryString, _json, CancellationToken)).ShouldNotBeNull();

    private static Task<HttpResponseMessage> PostAsync(TestUser trainer, string path) =>
        trainer.Http.PostAsync(path, content: null, CancellationToken);

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method, string suffix)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), _clients + suffix)
        {
            Content = method is "POST" or "PUT" ? JsonContent.Create(new { }) : null,
        };
        return await http.SendAsync(request, CancellationToken);
    }

    private static string?[] Codes(JsonElement errors, string field) =>
        [.. errors.GetProperty(field).EnumerateArray().Select(e => e.GetString())];

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
