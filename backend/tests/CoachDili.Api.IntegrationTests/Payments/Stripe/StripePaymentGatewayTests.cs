using System.Collections.Specialized;
using System.Net;
using System.Text;
using System.Web;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Stripe;

namespace CoachDili.Api.IntegrationTests.Payments.Stripe;

/// <summary>The real gateway against a recording HTTP handler (no calls to Stripe).</summary>
public sealed class StripePaymentGatewayTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly DateTimeOffset _expiresAt = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly RecordingStripeHandler _stripe = new();
    private WebApplicationFactory<Program>? _host;

    public override async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        await base.DisposeAsync();
    }

    [Fact]
    public async Task CreateCheckoutSession_CreatesTheCustomerOnceAndSendsTheOrderSnapshot()
    {
        var client = await CreateClientAsync();
        var first = NewRequest(client, Guid.NewGuid());
        var second = NewRequest(client, Guid.NewGuid());

        var session = (await CreateAsync(first)).Value;
        await CreateAsync(second);

        session.ShouldBe(new CheckoutSession("cs_test_1", new Uri("https://checkout.stripe.com/c/pay/cs_test_1")));

        var customer = _stripe.Requests.Where(r => r.Path == "/v1/customers").ShouldHaveSingleItem();
        customer.IdempotencyKey.ShouldBe($"customer-{client.Id.Value}");
        customer.Form.AllKeys.Order().ShouldBe(["email", "metadata[clientId]", "name"]);
        (customer.Form["email"], customer.Form["name"], customer.Form["metadata[clientId]"])
            .ShouldBe(("anna@example.com", "Anna Muster", client.Id.Value.ToString()));

        var checkout = _stripe.Requests.First(r => r.Path == "/v1/checkout/sessions");
        checkout.IdempotencyKey.ShouldBe($"checkout-{first.OrderId}");
        var form = checkout.Form;
        form["mode"].ShouldBe("payment");
        form["customer"].ShouldBe("cus_test_1");
        form["client_reference_id"].ShouldBe(first.OrderId.ToString());
        form["metadata[orderId]"].ShouldBe(first.OrderId.ToString());
        form["payment_intent_data[metadata][orderId]"].ShouldBe(first.OrderId.ToString());
        form["line_items[0][quantity]"].ShouldBe("1");
        form["line_items[0][price_data][currency]"].ShouldBe("chf");
        form["line_items[0][price_data][unit_amount]"].ShouldBe("12050");
        form["line_items[0][price_data][product_data][name]"].ShouldBe("10er-Abo");
        form["locale"].ShouldBe("en");
        form["expires_at"].ShouldBe(_expiresAt.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
        form["success_url"].ShouldBe($"https://coachdili.test/checkout/success?orderId={first.OrderId}");
        form["cancel_url"].ShouldBe($"https://coachdili.test/checkout/cancelled?orderId={first.OrderId}");
        _stripe.Requests.Count(r => r.Path == "/v1/checkout/sessions").ShouldBe(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task CreateCheckoutSession_StripeError_ReturnsProviderUnavailable(HttpStatusCode status)
    {
        _stripe.CheckoutStatus = status;

        var result = await CreateAsync(NewRequest(await CreateClientAsync(), Guid.NewGuid()));

        result.Error.ShouldBe(PaymentGatewayErrors.ProviderUnavailable);
    }

    [Fact]
    public async Task CreateCheckoutSession_NetworkFailure_ReturnsProviderUnavailable()
    {
        _stripe.ThrowNetworkError = true;

        var result = await CreateAsync(NewRequest(await CreateClientAsync(), Guid.NewGuid()));

        result.Error.ShouldBe(PaymentGatewayErrors.ProviderUnavailable);
    }

    [Fact]
    public async Task CreateCheckoutSession_WithoutSecretKey_DoesNotCallStripe()
    {
        var result = await CreateAsync(NewRequest(await CreateClientAsync(), Guid.NewGuid()), secretKey: "");

        result.Error.ShouldBe(PaymentGatewayErrors.ProviderUnavailable);
        _stripe.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExpireCheckoutSession_OpenSession_Succeeds()
    {
        await using var scope = Host().Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<StripePaymentGateway>().ExpireCheckoutSessionAsync("cs_test_1", CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _stripe.Requests.ShouldHaveSingleItem().Path.ShouldBe("/v1/checkout/sessions/cs_test_1/expire");
    }

    [Fact]
    public async Task ExpireCheckoutSession_SessionNotOpen_ReturnsCheckoutSessionNotOpen()
    {
        _stripe.ExpireStatus = HttpStatusCode.BadRequest;
        await using var scope = Host().Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<StripePaymentGateway>().ExpireCheckoutSessionAsync("cs_test_1", CancellationToken);

        result.Error.ShouldBe(PaymentGatewayErrors.CheckoutSessionNotOpen);
    }

    private WebApplicationFactory<Program> Host(string secretKey = "sk_test_123") => _host ??= Factory.WithWebHostBuilder(builder =>
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection([new("Stripe:SecretKey", secretKey), new("Stripe:UseFakeGateway", "false")]));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<StripeClient>();
            services.AddSingleton(new StripeClient(new StripeClientOptions
            {
                ApiKey = "sk_test_123",
                HttpClient = new SystemNetHttpClient(new HttpClient(_stripe), maxNetworkRetries: 0),
            }));
        });
    });

    private async Task<CoachDili.Domain.Abstractions.Result<CheckoutSession>> CreateAsync(CheckoutSessionRequest request, string secretKey = "sk_test_123")
    {
        await using var scope = Host(secretKey).Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IPaymentGateway>().ShouldBeOfType<StripePaymentGateway>();
        return await scope.ServiceProvider.GetRequiredService<IPaymentGateway>().CreateCheckoutSessionAsync(request, CancellationToken);
    }

    private async Task<Client> CreateClientAsync()
    {
        var client = Client.Create("Anna", "Muster", "anna@example.com", null, null, Language.En, "Knee", new DateOnly(2026, 12, 8)).Value;
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Clients.Add(client);
        await db.SaveChangesAsync(CancellationToken);
        return client;
    }

    private static CheckoutSessionRequest NewRequest(Client client, Guid orderId) => new(
        orderId,
        new CheckoutCustomer(client.Id.Value, client.Email, $"{client.FirstName} {client.LastName}"),
        "10er-Abo",
        Money.Create(120.50m, "CHF").Value,
        Language.En,
        _expiresAt);

    private sealed record RecordedRequest(string Path, string? IdempotencyKey, NameValueCollection Form);

    private sealed class RecordingStripeHandler : HttpMessageHandler
    {
        private readonly List<RecordedRequest> _requests = [];

        public HttpStatusCode CheckoutStatus { get; set; } = HttpStatusCode.OK;

        public HttpStatusCode ExpireStatus { get; set; } = HttpStatusCode.OK;

        public bool ThrowNetworkError { get; set; }

        public IReadOnlyList<RecordedRequest> Requests => _requests;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (ThrowNetworkError)
            {
                throw new HttpRequestException("Connection refused");
            }

            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;
            var idempotencyKey = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null;
            _requests.Add(new RecordedRequest(path, idempotencyKey, HttpUtility.ParseQueryString(body)));

            return path switch
            {
                "/v1/customers" => Json(HttpStatusCode.OK, """{"id":"cus_test_1","object":"customer"}"""),
                "/v1/checkout/sessions" when CheckoutStatus != HttpStatusCode.OK => Error(CheckoutStatus),
                "/v1/checkout/sessions" => Json(HttpStatusCode.OK, """{"id":"cs_test_1","object":"checkout.session","url":"https://checkout.stripe.com/c/pay/cs_test_1"}"""),
                _ when path.EndsWith("/expire", StringComparison.Ordinal) && ExpireStatus != HttpStatusCode.OK => Error(ExpireStatus),
                _ when path.EndsWith("/expire", StringComparison.Ordinal) => Json(HttpStatusCode.OK, """{"id":"cs_test_1","object":"checkout.session","status":"expired"}"""),
                _ => Error(HttpStatusCode.NotFound),
            };
        }

        private static HttpResponseMessage Error(HttpStatusCode status) =>
            Json(status, """{"error":{"type":"invalid_request_error","code":"test_error","message":"Test error"}}""");

        private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
