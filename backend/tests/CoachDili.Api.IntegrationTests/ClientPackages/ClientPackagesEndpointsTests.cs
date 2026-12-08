using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.ClientPackages;
using CoachDili.Application.Common;
using CoachDili.Domain.Packages;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.ClientPackages;

public sealed class ClientPackagesEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _clientPackages = "/api/trainer/client-packages";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public async Task Sell_WithOverrides_Returns201AndSnapshotsTheProduct()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var packageId = await CreatePackageAsync(trainer, "10er-Abo", validityDays: 180);
        var validFrom = new DateOnly(2027, 1, 1);

        var response = await trainer.Http.PostAsJsonAsync(
            Sales(clientId), new SellPackageRequest(packageId, 850.50m, validFrom), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
        response.Headers.Location.ShouldBe(new Uri($"{_clientPackages}/{id}", UriKind.Relative));

        var sold = await GetAsync(trainer, id);
        sold.ShouldBe(new ClientPackageDto(
            id, clientId, packageId, PackageKind.Package, "10er-Abo", 10, 60, new MoneyDto(850.50m, "CHF"), new MoneyDto(0m, "CHF"), new MoneyDto(850.50m, "CHF"),
            ClientPackageSource.TrainerSale, sold.SoldAt, validFrom, new DateOnly(2027, 6, 30), UsedCredits: 0, RemainingCredits: 10,
            ClientPackageStatus.Active, CancelledAt: null, sold.Version));
    }

    [Fact]
    public async Task Sell_WithoutOverrides_UsesTheProductPriceAndStartsToday()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var packageId = await CreatePackageAsync(trainer, "10er-Abo", validityDays: 30);

        var sold = await GetAsync(trainer, await SellAsync(trainer, clientId, new SellPackageRequest(packageId, null, null)));

        sold.Price.ShouldBe(new MoneyDto(1000m, "CHF"));
        var utcToday = DateOnly.FromDateTime(DateTime.UtcNow);
        sold.ValidFrom.ShouldBeInRange(utcToday.AddDays(-1), utcToday.AddDays(1));
        sold.ValidUntil.ShouldBe(sold.ValidFrom.AddDays(30));
    }

    [Fact]
    public async Task Sell_InactiveProduct_Returns422()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var packageId = await CreatePackageAsync(trainer, "10er-Abo");
        await PostAsync(trainer, $"/api/trainer/packages/{packageId}/deactivate");

        var response = await trainer.Http.PostAsJsonAsync(Sales(clientId), new SellPackageRequest(packageId, null, null), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("Packages.Inactive");
    }

    [Fact]
    public async Task Sell_ArchivedClient_Returns409()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        await PostAsync(trainer, $"/api/trainer/clients/{clientId}/archive");
        var packageId = await CreatePackageAsync(trainer, "10er-Abo");

        var response = await trainer.Http.PostAsJsonAsync(Sales(clientId), new SellPackageRequest(packageId, null, null), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("Clients.Archived");
    }

    [Fact]
    public async Task Sell_UnknownClientOrProduct_Returns404()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var packageId = await CreatePackageAsync(trainer, "10er-Abo");

        var unknownClient = await trainer.Http.PostAsJsonAsync(Sales(Guid.NewGuid()), new SellPackageRequest(packageId, null, null), _json, CancellationToken);
        var unknownProduct = await trainer.Http.PostAsJsonAsync(Sales(clientId), new SellPackageRequest(Guid.NewGuid(), null, null), _json, CancellationToken);

        unknownClient.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(unknownClient)).ShouldBe("Clients.NotFound");
        unknownProduct.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(unknownProduct)).ShouldBe("Packages.NotFound");
    }

    [Fact]
    public async Task Sell_InvalidPrice_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var packageId = await CreatePackageAsync(trainer, "10er-Abo");

        var response = await trainer.Http.PostAsJsonAsync(Sales(clientId), new SellPackageRequest(packageId, -5m, null), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(response)).GetProperty("errors"), "price").ShouldBe([ClientPackageErrors.PriceInvalid]);
    }

    [Fact]
    public async Task List_ReturnsOnlyThePackagesOfTheClientNewestFirstWithDerivedStatus()
    {
        var trainer = await SignInAsTrainerAsync();
        var anna = await CreateClientAsync(trainer, "anna@example.com");
        var bea = await CreateClientAsync(trainer, "bea@example.com");
        var packageId = await CreatePackageAsync(trainer, "10er-Abo", validityDays: 30);
        var expired = await SellAsync(trainer, anna, new SellPackageRequest(packageId, null, new DateOnly(2020, 1, 1)));
        var active = await SellAsync(trainer, anna, new SellPackageRequest(packageId, null, null));
        await SellAsync(trainer, bea, new SellPackageRequest(packageId, null, null));

        var list = await trainer.Http.GetFromJsonAsync<List<ClientPackageDto>>(Sales(anna), _json, CancellationToken);

        list.ShouldNotBeNull().Select(p => (p.Id, p.Status)).ShouldBe([(active, ClientPackageStatus.Active), (expired, ClientPackageStatus.Expired)]);
    }

    [Fact]
    public async Task List_UnknownClient_Returns404()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.GetAsync(Sales(Guid.NewGuid()), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Extend_LaterDate_Returns204AndReopensAnExpiredPackage()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await SellNewAsync(trainer, validFrom: new DateOnly(2020, 1, 1));
        var sold = await GetAsync(trainer, id);
        sold.Status.ShouldBe(ClientPackageStatus.Expired);
        var validUntil = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);

        var response = await trainer.Http.PostAsJsonAsync($"{_clientPackages}/{id}/extend", new ExtendClientPackageRequest(validUntil, sold.Version), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var extended = await GetAsync(trainer, id);
        (extended.ValidUntil, extended.Status).ShouldBe((validUntil, ClientPackageStatus.Active));
        extended.Version.ShouldNotBe(sold.Version);
    }

    [Fact]
    public async Task Extend_NotLater_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await SellNewAsync(trainer, validFrom: new DateOnly(2027, 1, 1));
        var sold = await GetAsync(trainer, id);

        var response = await trainer.Http.PostAsJsonAsync(
            $"{_clientPackages}/{id}/extend", new ExtendClientPackageRequest(sold.ValidUntil!.Value, sold.Version), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(response)).GetProperty("errors"), "validUntil").ShouldBe([ClientPackageErrors.ValidUntilNotLater]);
    }

    [Fact]
    public async Task Extend_StaleVersion_Returns409()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await SellNewAsync(trainer, validFrom: new DateOnly(2027, 1, 1));
        var sold = await GetAsync(trainer, id);

        var response = await trainer.Http.PostAsJsonAsync(
            $"{_clientPackages}/{id}/extend", new ExtendClientPackageRequest(new DateOnly(2030, 1, 1), sold.Version + 1), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("Common.ConcurrencyConflict");
        (await GetAsync(trainer, id)).ValidUntil.ShouldBe(sold.ValidUntil);
    }

    [Fact]
    public async Task Cancel_Returns204AndRejectsRepeats()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await SellNewAsync(trainer);
        var sold = await GetAsync(trainer, id);

        var response = await trainer.Http.PostAsJsonAsync($"{_clientPackages}/{id}/cancel", new CancelClientPackageRequest(sold.Version), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cancelled = await GetAsync(trainer, id);
        cancelled.Status.ShouldBe(ClientPackageStatus.Cancelled);
        cancelled.CancelledAt.ShouldNotBeNull();

        var again = await trainer.Http.PostAsJsonAsync($"{_clientPackages}/{id}/cancel", new CancelClientPackageRequest(cancelled.Version), _json, CancellationToken);
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(again)).ShouldBe("ClientPackages.AlreadyCancelled");
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/extend")]
    [InlineData("POST", "/cancel")]
    public async Task Endpoints_UnknownClientPackage_Return404(string method, string suffix)
    {
        var trainer = await SignInAsTrainerAsync();
        using var request = new HttpRequestMessage(new HttpMethod(method), $"{_clientPackages}/{Guid.NewGuid()}{suffix}")
        {
            Content = method == "POST" ? JsonContent.Create(new { validUntil = "2030-01-01", version = 1 }) : null,
        };

        var response = await trainer.Http.SendAsync(request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(response)).ShouldBe("ClientPackages.NotFound");
    }

    [Theory]
    [InlineData("GET", "/api/trainer/clients/00000000-0000-0000-0000-000000000001/packages")]
    [InlineData("POST", "/api/trainer/clients/00000000-0000-0000-0000-000000000001/packages")]
    [InlineData("GET", "/api/trainer/client-packages/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/trainer/client-packages/00000000-0000-0000-0000-000000000001/extend")]
    [InlineData("POST", "/api/trainer/client-packages/00000000-0000-0000-0000-000000000001/cancel")]
    public async Task Endpoints_RequireTheTrainerRole(string method, string path)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method, path);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var client = await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await SendAsync(client.Http, method, path);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static string Sales(Guid clientId) => $"/api/trainer/clients/{clientId}/packages";

    private static async Task<Guid> CreateClientAsync(TestUser trainer, string email)
    {
        var response = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/clients", new CreateClientRequest("Anna", "Muster", email, null, null, null, null), CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<Guid> CreatePackageAsync(TestUser trainer, string name, int? validityDays = 180)
    {
        var response = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/packages", new CreatePackageRequest(PackageKind.Package, name, null, 10, 60, 1000m, validityDays, false, 0), _json, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<Guid> SellAsync(TestUser trainer, Guid clientId, SellPackageRequest request)
    {
        var response = await trainer.Http.PostAsJsonAsync(Sales(clientId), request, _json, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<Guid> SellNewAsync(TestUser trainer, DateOnly? validFrom = null)
    {
        var clientId = await CreateClientAsync(trainer, $"{Guid.NewGuid():N}@example.com");
        var packageId = await CreatePackageAsync(trainer, $"Abo {Guid.NewGuid():N}", validityDays: 30);
        return await SellAsync(trainer, clientId, new SellPackageRequest(packageId, null, validFrom));
    }

    private static async Task<ClientPackageDto> GetAsync(TestUser trainer, Guid id) =>
        (await trainer.Http.GetFromJsonAsync<ClientPackageDto>($"{_clientPackages}/{id}", _json, CancellationToken)).ShouldNotBeNull();

    private static Task<HttpResponseMessage> PostAsync(TestUser trainer, string path) =>
        trainer.Http.PostAsync(path, content: null, CancellationToken);

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "POST" ? JsonContent.Create(new { }) : null,
        };
        return await http.SendAsync(request, CancellationToken);
    }

    private static string?[] Codes(JsonElement errors, string field) =>
        [.. errors.GetProperty(field).EnumerateArray().Select(e => e.GetString())];

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await ReadJsonAsync(response)).GetProperty("code").GetString();

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
