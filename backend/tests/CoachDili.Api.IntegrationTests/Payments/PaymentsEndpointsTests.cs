using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.ClientPackages;
using CoachDili.Application.Clients.GetClientById;
using CoachDili.Application.Common;
using CoachDili.Application.Payments;
using CoachDili.Application.Settings.GetPracticeSettings;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Payments;

public sealed class PaymentsEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // Yesterday (UTC) is never in the future in the practice time zone.
    private static readonly DateOnly _yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    [Fact]
    public async Task Record_ValidRequest_Returns201AndThePaymentIsListed()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var clientPackageId = await SellAsync(trainer, clientId, "10er-Abo");

        var response = await trainer.Http.PostAsJsonAsync(
            Payments(clientId), new RecordPaymentRequest(400m, PaymentMethod.Twint, _yesterday, clientPackageId, " On site "), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
        var payment = (await ListAsync(trainer, clientId)).Items.ShouldHaveSingleItem();
        payment.ShouldBe(new PaymentDto(
            id, clientId, clientPackageId, "10er-Abo", new MoneyDto(400m, "CHF"), new MoneyDto(0m, "CHF"), PaymentMethod.Twint,
            _yesterday, "On site", IsVoided: false, VoidReason: null, VoidedAt: null, payment.CreatedAt));
    }

    [Fact]
    public async Task Outstanding_CountsNonVoidedPaymentsOfNonCancelledPackages()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var abo = await SellAsync(trainer, clientId, "10er-Abo");
        var cancelled = await SellAsync(trainer, clientId, "5er-Abo");
        await CancelClientPackageAsync(trainer, cancelled);

        await RecordAsync(trainer, clientId, new RecordPaymentRequest(400m, PaymentMethod.Cash, _yesterday, abo, null));
        var voided = await RecordAsync(trainer, clientId, new RecordPaymentRequest(100m, PaymentMethod.Cash, _yesterday, abo, null));
        (await VoidAsync(trainer, voided, "Typo")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await RecordAsync(trainer, clientId, new RecordPaymentRequest(50m, PaymentMethod.Other, _yesterday, null, "Unrelated"));

        var clientPackage = await GetClientPackageAsync(trainer, abo);
        (clientPackage.PaidAmount, clientPackage.OutstandingAmount).ShouldBe((new MoneyDto(400m, "CHF"), new MoneyDto(600m, "CHF")));
        (await GetClientAsync(trainer, clientId)).OutstandingAmount.ShouldBe(new MoneyDto(600m, "CHF"));
    }

    [Fact]
    public async Task Outstanding_Overpaid_IsNegative()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var abo = await SellAsync(trainer, clientId, "10er-Abo");

        await RecordAsync(trainer, clientId, new RecordPaymentRequest(1100m, PaymentMethod.BankTransfer, _yesterday, abo, null));

        (await GetClientPackageAsync(trainer, abo)).OutstandingAmount.ShouldBe(new MoneyDto(-100m, "CHF"));
        (await GetClientAsync(trainer, clientId)).OutstandingAmount.ShouldBe(new MoneyDto(-100m, "CHF"));
    }

    [Fact]
    public async Task Record_InvalidFields_Returns400WithAnErrorPerField()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");

        var response = await trainer.Http.PostAsJsonAsync(
            Payments(clientId), new RecordPaymentRequest(0m, PaymentMethod.Stripe, _yesterday.AddDays(5), null, null), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        Codes(errors, "amount").ShouldBe([PaymentErrors.AmountInvalid]);
        Codes(errors, "method").ShouldBe([PaymentErrors.MethodInvalid]);
        Codes(errors, "paidAt").ShouldBe([PaymentErrors.PaidAtInvalid]);
    }

    [Fact]
    public async Task Record_ClientPackageOfAnotherClient_Returns404()
    {
        var trainer = await SignInAsTrainerAsync();
        var anna = await CreateClientAsync(trainer, "anna@example.com");
        var bea = await CreateClientAsync(trainer, "bea@example.com");
        var beasPackage = await SellAsync(trainer, bea, "10er-Abo");

        var response = await trainer.Http.PostAsJsonAsync(
            Payments(anna), new RecordPaymentRequest(10m, PaymentMethod.Cash, _yesterday, beasPackage, null), _json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(response)).ShouldBe("ClientPackages.NotFound");
    }

    [Fact]
    public async Task RecordAndList_UnknownClient_Return404()
    {
        var trainer = await SignInAsTrainerAsync();
        var unknown = Guid.NewGuid();

        var record = await trainer.Http.PostAsJsonAsync(
            Payments(unknown), new RecordPaymentRequest(10m, PaymentMethod.Cash, _yesterday, null, null), _json, CancellationToken);
        var list = await trainer.Http.GetAsync(Payments(unknown), CancellationToken);

        record.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        list.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Record_LocksThePracticeCurrency()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");

        await RecordAsync(trainer, clientId, new RecordPaymentRequest(10m, PaymentMethod.Cash, _yesterday, null, null));

        var settings = await trainer.Http.GetFromJsonAsync<PracticeSettingsDetailsDto>("/api/trainer/settings", _json, CancellationToken);
        settings.ShouldNotBeNull().CurrencyLocked.ShouldBeTrue();
    }

    [Fact]
    public async Task List_IsPagedNewestPaymentDateFirst()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var oldest = await RecordAsync(trainer, clientId, new RecordPaymentRequest(1m, PaymentMethod.Cash, _yesterday.AddDays(-2), null, null));
        var newest = await RecordAsync(trainer, clientId, new RecordPaymentRequest(2m, PaymentMethod.Cash, _yesterday, null, null));
        var middle = await RecordAsync(trainer, clientId, new RecordPaymentRequest(3m, PaymentMethod.Cash, _yesterday.AddDays(-1), null, null));

        var first = await ListAsync(trainer, clientId, "?pageSize=2");
        var second = await ListAsync(trainer, clientId, "?page=2&pageSize=2");

        first.Items.Select(p => p.Id).ShouldBe([newest, middle]);
        first.TotalCount.ShouldBe(3);
        second.Items.Select(p => p.Id).ShouldBe([oldest]);
    }

    [Fact]
    public async Task Void_Returns204AndRejectsRepeats()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var id = await RecordAsync(trainer, clientId, new RecordPaymentRequest(10m, PaymentMethod.Cash, _yesterday, null, null));

        (await VoidAsync(trainer, id, "Wrong amount")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var payment = (await ListAsync(trainer, clientId)).Items.ShouldHaveSingleItem();
        (payment.IsVoided, payment.VoidReason).ShouldBe((true, "Wrong amount"));
        payment.VoidedAt.ShouldNotBeNull();

        var again = await VoidAsync(trainer, id, "Again");
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(again)).ShouldBe("Payments.AlreadyVoided");
    }

    [Fact]
    public async Task Void_WithoutReason_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();
        var clientId = await CreateClientAsync(trainer, "anna@example.com");
        var id = await RecordAsync(trainer, clientId, new RecordPaymentRequest(10m, PaymentMethod.Cash, _yesterday, null, null));

        var response = await VoidAsync(trainer, id, " ");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(response)).GetProperty("errors"), "reason").ShouldBe([PaymentErrors.VoidReasonRequired]);
    }

    [Fact]
    public async Task Void_UnknownPayment_Returns404()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await VoidAsync(trainer, Guid.NewGuid(), "Typo");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(response)).ShouldBe("Payments.NotFound");
    }

    [Theory]
    [InlineData("GET", "/api/trainer/clients/00000000-0000-0000-0000-000000000001/payments")]
    [InlineData("POST", "/api/trainer/clients/00000000-0000-0000-0000-000000000001/payments")]
    [InlineData("POST", "/api/trainer/payments/00000000-0000-0000-0000-000000000001/void")]
    public async Task Endpoints_RequireTheTrainerRole(string method, string path)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method, path);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var client = await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await SendAsync(client.Http, method, path);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static string Payments(Guid clientId) => $"/api/trainer/clients/{clientId}/payments";

    private static async Task<Guid> CreateClientAsync(TestUser trainer, string email)
    {
        var response = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/clients", new CreateClientRequest("Anna", "Muster", email, null, null, null, null), CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ReadIdAsync(response);
    }

    /// <summary>Creates a product (price 1000) and sells it to the client.</summary>
    private static async Task<Guid> SellAsync(TestUser trainer, Guid clientId, string productName)
    {
        var product = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/packages", new CreatePackageRequest(PackageKind.Package, productName, null, 10, 60, 1000m, 180, false, 0), _json, CancellationToken);
        product.StatusCode.ShouldBe(HttpStatusCode.Created);

        var sale = await trainer.Http.PostAsJsonAsync(
            $"/api/trainer/clients/{clientId}/packages", new SellPackageRequest(await ReadIdAsync(product), null, null), _json, CancellationToken);
        sale.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ReadIdAsync(sale);
    }

    private static async Task CancelClientPackageAsync(TestUser trainer, Guid id)
    {
        var version = (await GetClientPackageAsync(trainer, id)).Version;
        var response = await trainer.Http.PostAsJsonAsync($"/api/trainer/client-packages/{id}/cancel", new CancelClientPackageRequest(version), _json, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<Guid> RecordAsync(TestUser trainer, Guid clientId, RecordPaymentRequest request)
    {
        var response = await trainer.Http.PostAsJsonAsync(Payments(clientId), request, _json, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ReadIdAsync(response);
    }

    private static Task<HttpResponseMessage> VoidAsync(TestUser trainer, Guid id, string? reason) =>
        trainer.Http.PostAsJsonAsync($"/api/trainer/payments/{id}/void", new VoidPaymentRequest(reason), _json, CancellationToken);

    private static async Task<PagedList<PaymentDto>> ListAsync(TestUser trainer, Guid clientId, string queryString = "") =>
        (await trainer.Http.GetFromJsonAsync<PagedList<PaymentDto>>(Payments(clientId) + queryString, _json, CancellationToken)).ShouldNotBeNull();

    private static async Task<ClientPackageDto> GetClientPackageAsync(TestUser trainer, Guid id) =>
        (await trainer.Http.GetFromJsonAsync<ClientPackageDto>($"/api/trainer/client-packages/{id}", _json, CancellationToken)).ShouldNotBeNull();

    private static async Task<ClientDetailsDto> GetClientAsync(TestUser trainer, Guid id) =>
        (await trainer.Http.GetFromJsonAsync<ClientDetailsDto>($"/api/trainer/clients/{id}", _json, CancellationToken)).ShouldNotBeNull();

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;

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
