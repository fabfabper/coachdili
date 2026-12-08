using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Common;
using CoachDili.Application.Me.GetMyPackages;
using CoachDili.Application.Me.GetMyPayments;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Me;

public sealed class PackagesAndPaymentsEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // Yesterday (UTC) is never in the future in the practice time zone.
    private static readonly DateOnly _yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    [Fact]
    public async Task GetPackages_ReturnsOnlyTheOwnPackagesWithCreditsAndOutstandingAmount()
    {
        var trainer = await SignInAsTrainerAsync();
        var anna = await CreateClientAsync(trainer, "anna@example.com");
        var bea = await CreateClientAsync(trainer, "bea@example.com");
        var product = await CreateProductAsync(trainer, "10er-Abo");
        var validFrom = new DateOnly(2027, 1, 1);
        var annas = await SellAsync(trainer, anna, new SellPackageRequest(product, 900m, validFrom));
        await SellAsync(trainer, bea, new SellPackageRequest(product, null, null));
        await RecordAsync(trainer, anna, new RecordPaymentRequest(300m, PaymentMethod.Cash, _yesterday, annas, null));
        var client = await SignInAsClientAsync(anna);

        var response = await client.Http.GetAsync("/api/me/packages", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync(CancellationToken);
        json.ShouldNotContain("version", Case.Insensitive);
        var package = JsonSerializer.Deserialize<List<MyPackageDto>>(json, _json).ShouldNotBeNull().ShouldHaveSingleItem();
        package.ShouldBe(new MyPackageDto(
            annas, PackageKind.Package, "10er-Abo", 10, 60, validFrom, new DateOnly(2027, 6, 30), UsedCredits: 0, RemainingCredits: 10,
            ClientPackageStatus.Active, new MoneyDto(900m, "CHF"), new MoneyDto(300m, "CHF"), new MoneyDto(600m, "CHF"), package.SoldAt));
    }

    [Fact]
    public async Task GetPayments_ReturnsOnlyTheOwnNonVoidedPaymentsWithoutTheNote()
    {
        var trainer = await SignInAsTrainerAsync();
        var anna = await CreateClientAsync(trainer, "anna@example.com");
        var bea = await CreateClientAsync(trainer, "bea@example.com");
        var annas = await SellAsync(trainer, anna, new SellPackageRequest(await CreateProductAsync(trainer, "10er-Abo"), null, null));
        var kept = await RecordAsync(trainer, anna, new RecordPaymentRequest(300m, PaymentMethod.Twint, _yesterday, annas, "Internal note"));
        var voided = await RecordAsync(trainer, anna, new RecordPaymentRequest(5m, PaymentMethod.Cash, _yesterday, null, null));
        (await trainer.Http.PostAsJsonAsync($"/api/trainer/payments/{voided}/void", new VoidPaymentRequest("Typo"), _json, CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await RecordAsync(trainer, bea, new RecordPaymentRequest(70m, PaymentMethod.Cash, _yesterday, null, null));
        var client = await SignInAsClientAsync(anna);

        var response = await client.Http.GetAsync("/api/me/payments", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync(CancellationToken);
        json.ShouldNotContain("Internal note");
        var page = JsonSerializer.Deserialize<PagedList<MyPaymentDto>>(json, _json).ShouldNotBeNull();
        page.TotalCount.ShouldBe(1);
        page.Items.ShouldHaveSingleItem().ShouldBe(new MyPaymentDto(
            kept, annas, "10er-Abo", new MoneyDto(300m, "CHF"), new MoneyDto(0m, "CHF"), PaymentMethod.Twint, _yesterday));
    }

    [Fact]
    public async Task GetPayments_InvalidPageSize_Returns400()
    {
        var client = await SignInAsClientAsync(Guid.NewGuid());

        var response = await client.Http.GetAsync("/api/me/payments?pageSize=101", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/api/me/packages")]
    [InlineData("/api/me/payments")]
    public async Task Endpoints_RequireTheClientRole(string path)
    {
        (await CreateHttpsClient().GetAsync(path, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var trainer = await SignInAsTrainerAsync();
        (await trainer.Http.GetAsync(path, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<Guid> CreateClientAsync(TestUser trainer, string email) =>
        await ReadIdAsync(await trainer.Http.PostAsJsonAsync(
            "/api/trainer/clients", new CreateClientRequest("Anna", "Muster", email, null, null, null, null), CancellationToken));

    private static async Task<Guid> CreateProductAsync(TestUser trainer, string name) =>
        await ReadIdAsync(await trainer.Http.PostAsJsonAsync(
            "/api/trainer/packages", new CreatePackageRequest(PackageKind.Package, name, null, 10, 60, 1000m, 180, false, 0), _json, CancellationToken));

    private static async Task<Guid> SellAsync(TestUser trainer, Guid clientId, SellPackageRequest request) =>
        await ReadIdAsync(await trainer.Http.PostAsJsonAsync($"/api/trainer/clients/{clientId}/packages", request, _json, CancellationToken));

    private static async Task<Guid> RecordAsync(TestUser trainer, Guid clientId, RecordPaymentRequest request) =>
        await ReadIdAsync(await trainer.Http.PostAsJsonAsync($"/api/trainer/clients/{clientId}/payments", request, _json, CancellationToken));

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }
}
