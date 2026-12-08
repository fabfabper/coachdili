using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Common;
using CoachDili.Application.Packages;
using CoachDili.Application.Settings.GetPracticeSettings;
using CoachDili.Domain.Packages;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Packages;

public sealed class PackagesEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _packages = "/api/trainer/packages";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public async Task Create_ValidRequest_Returns201AndTheProductCanBeRead()
    {
        var trainer = await SignInAsTrainerAsync();
        var request = NewPackage("10er-Abo") with { Description = "Ten sessions", Price = 1200.50m, ValidityDays = 180, IsAvailableOnline = true, SortOrder = 2 };

        var response = await trainer.Http.PostAsJsonAsync(_packages, request, _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
        response.Headers.Location.ShouldBe(new Uri($"{_packages}/{id}", UriKind.Relative));

        var package = await GetAsync(trainer, id);
        package.ShouldBe(new PackageDto(
            id, PackageKind.Package, "10er-Abo", "Ten sessions", 10, 60, new MoneyDto(1200.50m, "CHF"), 180,
            IsActive: true, IsAvailableOnline: true, SortOrder: 2, package.CreatedAt));
    }

    [Fact]
    public async Task Create_InvalidFields_Returns400WithAnErrorPerField()
    {
        var trainer = await SignInAsTrainerAsync();
        var request = NewPackage(" ") with { Kind = PackageKind.SingleSession, SessionCount = 5, SessionDurationMinutes = 50, Price = 0 };

        var response = await trainer.Http.PostAsJsonAsync(_packages, request, _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        Codes(errors, "name").ShouldBe([PackageErrors.NameRequired]);
        Codes(errors, "sessionCount").ShouldBe([PackageErrors.SessionCountInvalid]);
        Codes(errors, "sessionDurationMinutes").ShouldBe([PackageErrors.SessionDurationInvalid]);
        Codes(errors, "price").ShouldBe([PackageErrors.PriceInvalid]);
    }

    [Fact]
    public async Task Create_NameOfAnotherActiveProduct_Returns409CaseInsensitively()
    {
        var trainer = await SignInAsTrainerAsync();
        await CreateAsync(trainer, NewPackage("10er-Abo"));

        var response = await trainer.Http.PostAsJsonAsync(_packages, NewPackage("10ER-abo"), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Packages.NameAlreadyInUse");
    }

    [Fact]
    public async Task Create_NameOfAnInactiveProduct_IsAllowed()
    {
        var trainer = await SignInAsTrainerAsync();
        var old = await CreateAsync(trainer, NewPackage("10er-Abo"));
        await PostAsync(trainer, $"{_packages}/{old}/deactivate");

        var response = await trainer.Http.PostAsJsonAsync(_packages, NewPackage("10er-Abo"), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Create_LocksThePracticeCurrency()
    {
        var trainer = await SignInAsTrainerAsync();
        (await GetSettingsAsync(trainer)).CurrencyLocked.ShouldBeFalse();

        await CreateAsync(trainer, NewPackage("10er-Abo"));

        (await GetSettingsAsync(trainer)).CurrencyLocked.ShouldBeTrue();
    }

    [Fact]
    public async Task Update_ValidRequest_Returns204AndSavesAllFields()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, NewPackage("10er-Abo"));
        var request = new UpdatePackageRequest("5er-Abo", "Five", 5, 45, 450m, null, IsAvailableOnline: true, SortOrder: 1);

        var response = await trainer.Http.PutAsJsonAsync($"{_packages}/{id}", request, _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var package = await GetAsync(trainer, id);
        (package.Kind, package.Name, package.Description, package.SessionCount, package.SessionDurationMinutes, package.Price, package.ValidityDays, package.IsAvailableOnline, package.SortOrder)
            .ShouldBe((PackageKind.Package, "5er-Abo", "Five", 5, 45, new MoneyDto(450m, "CHF"), (int?)null, true, 1));
    }

    [Fact]
    public async Task Update_NameOfAnotherActiveProduct_Returns409AndKeepsTheOldName()
    {
        var trainer = await SignInAsTrainerAsync();
        await CreateAsync(trainer, NewPackage("Taken"));
        var id = await CreateAsync(trainer, NewPackage("10er-Abo"));

        var response = await trainer.Http.PutAsJsonAsync($"{_packages}/{id}", UpdateOf(NewPackage("TAKEN")), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await GetAsync(trainer, id)).Name.ShouldBe("10er-Abo");
    }

    [Fact]
    public async Task Update_OwnNameInOtherCase_IsAllowed()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, NewPackage("10er-Abo"));

        var response = await trainer.Http.PutAsJsonAsync($"{_packages}/{id}", UpdateOf(NewPackage("10ER-ABO")), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeactivateAndActivate_ChangeTheStatusAndRejectRepeats()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, NewPackage("10er-Abo"));

        (await PostAsync(trainer, $"{_packages}/{id}/deactivate")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(trainer, id)).IsActive.ShouldBeFalse();
        var again = await PostAsync(trainer, $"{_packages}/{id}/deactivate");
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync(again)).GetProperty("code").GetString().ShouldBe("Packages.AlreadyInactive");

        (await PostAsync(trainer, $"{_packages}/{id}/activate")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(trainer, id)).IsActive.ShouldBeTrue();
        (await PostAsync(trainer, $"{_packages}/{id}/activate")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Activate_NameNowUsedByAnotherActiveProduct_Returns409AndStaysInactive()
    {
        var trainer = await SignInAsTrainerAsync();
        var old = await CreateAsync(trainer, NewPackage("10er-Abo"));
        await PostAsync(trainer, $"{_packages}/{old}/deactivate");
        await CreateAsync(trainer, NewPackage("10er-Abo"));

        var response = await PostAsync(trainer, $"{_packages}/{old}/activate");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Packages.NameAlreadyInUse");
        (await GetAsync(trainer, old)).IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task List_FiltersByStatusAndSortsBySortOrderThenName()
    {
        var trainer = await SignInAsTrainerAsync();
        await CreateAsync(trainer, NewPackage("B") with { SortOrder = 1 });
        await CreateAsync(trainer, NewPackage("A") with { SortOrder = 1 });
        await CreateAsync(trainer, NewPackage("C") with { SortOrder = 0 });
        var inactive = await CreateAsync(trainer, NewPackage("D") with { SortOrder = 0 });
        await PostAsync(trainer, $"{_packages}/{inactive}/deactivate");

        (await ListAsync(trainer, "")).Select(p => p.Name).ShouldBe(["C", "D", "A", "B"]);
        (await ListAsync(trainer, "?status=Active")).Select(p => p.Name).ShouldBe(["C", "A", "B"]);
        (await ListAsync(trainer, "?status=Inactive")).Select(p => p.Id).ShouldBe([inactive]);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("PUT", "")]
    [InlineData("POST", "/activate")]
    [InlineData("POST", "/deactivate")]
    public async Task Endpoints_UnknownProduct_Return404(string method, string suffix)
    {
        var trainer = await SignInAsTrainerAsync();
        using var request = new HttpRequestMessage(new HttpMethod(method), $"{_packages}/{Guid.NewGuid()}{suffix}")
        {
            Content = method == "PUT" ? JsonContent.Create(UpdateOf(NewPackage("A"))) : null,
        };

        var response = await trainer.Http.SendAsync(request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Packages.NotFound");
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("GET", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("PUT", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/activate")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/deactivate")]
    public async Task Endpoints_RequireTheTrainerRole(string method, string suffix)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method, suffix);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var client = await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await SendAsync(client.Http, method, suffix);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static CreatePackageRequest NewPackage(string name) =>
        new(PackageKind.Package, name, null, 10, 60, 1000m, null, false, 0);

    private static UpdatePackageRequest UpdateOf(CreatePackageRequest request) =>
        new(request.Name, request.Description, request.SessionCount, request.SessionDurationMinutes, request.Price,
            request.ValidityDays, request.IsAvailableOnline, request.SortOrder);

    private static async Task<Guid> CreateAsync(TestUser trainer, CreatePackageRequest request)
    {
        var response = await trainer.Http.PostAsJsonAsync(_packages, request, _json, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<PackageDto> GetAsync(TestUser trainer, Guid id) =>
        (await trainer.Http.GetFromJsonAsync<PackageDto>($"{_packages}/{id}", _json, CancellationToken)).ShouldNotBeNull();

    private static async Task<List<PackageDto>> ListAsync(TestUser trainer, string queryString) =>
        (await trainer.Http.GetFromJsonAsync<List<PackageDto>>(_packages + queryString, _json, CancellationToken)).ShouldNotBeNull();

    private static async Task<PracticeSettingsDetailsDto> GetSettingsAsync(TestUser trainer) =>
        (await trainer.Http.GetFromJsonAsync<PracticeSettingsDetailsDto>("/api/trainer/settings", _json, CancellationToken)).ShouldNotBeNull();

    private static Task<HttpResponseMessage> PostAsync(TestUser trainer, string path) =>
        trainer.Http.PostAsync(path, content: null, CancellationToken);

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method, string suffix)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), _packages + suffix)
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
