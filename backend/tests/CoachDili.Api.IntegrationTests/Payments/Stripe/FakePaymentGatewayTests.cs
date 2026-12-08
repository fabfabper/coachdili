using System.Net;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Payments.Fake;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Stripe;

namespace CoachDili.Api.IntegrationTests.Payments.Stripe;

public sealed class FakePaymentGatewayTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task CreateCheckoutSession_PointsToTheDevPageAndIsIdempotentPerOrder()
    {
        var orderId = Guid.NewGuid();

        var first = await CreateAsync(orderId);
        var again = await CreateAsync(orderId);

        first.SessionId.ShouldStartWith("cs_fake_");
        first.Url.ShouldBe(new Uri($"https://coachdili.test/dev/fake-checkout?sessionId={first.SessionId}"));
        again.ShouldBe(first);
    }

    [Fact]
    public async Task DevPage_ShowsTheProductAndAmountHtmlEncoded()
    {
        var session = await CreateAsync(Guid.NewGuid(), productName: "<b>10er</b>");

        var response = await NoRedirectClient().GetAsync(session.Url.PathAndQuery, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync(CancellationToken);
        html.ShouldContain("&lt;b&gt;10er&lt;/b&gt;");
        html.ShouldContain("CHF 120.50");
    }

    [Fact]
    public async Task Pay_StoresAPaidCheckoutEventForFulfilmentAndRedirectsToSuccess()
    {
        var orderId = Guid.NewGuid();
        var session = await CreateAsync(orderId);

        var response = await NoRedirectClient().PostAsync($"/dev/fake-checkout/pay?sessionId={session.SessionId}", content: null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldBe(new Uri($"https://coachdili.test/checkout/success?orderId={orderId}"));

        var stored = (await StoredEventsAsync()).ShouldHaveSingleItem();
        stored.Type.ShouldBe(EventTypes.CheckoutSessionCompleted);
        var mapped = StripeEventMapper.Map(EventUtility.ParseEvent(stored.Payload, throwOnApiVersionMismatch: false))
            .ShouldBeOfType<CheckoutSessionPaid>();
        (mapped.SessionId, mapped.OrderId, mapped.AmountTotal).ShouldBe((session.SessionId, (Guid?)orderId, Money.Create(120.50m, "CHF").Value));
        mapped.PaymentIntentId.ShouldNotBeNullOrEmpty();

        // The event is parsed and routed to fulfilment; this test has no order, so it is rejected as unknown
        // (a full purchase is covered by OrderFulfilmentTests).
        await using var scope = Factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<StripeEventProcessor>().ProcessOnceAsync(CancellationToken)).ShouldBe(1);
        (await StoredEventsAsync()).Single().LastError.ShouldBe("Orders.NotFound");
    }

    [Fact]
    public async Task Pay_SessionNoLongerOpen_Returns404()
    {
        var session = await CreateAsync(Guid.NewGuid());
        var http = NoRedirectClient();
        await http.PostAsync($"/dev/fake-checkout/pay?sessionId={session.SessionId}", content: null, CancellationToken);

        var again = await http.PostAsync($"/dev/fake-checkout/pay?sessionId={session.SessionId}", content: null, CancellationToken);

        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await StoredEventsAsync()).Count.ShouldBe(1);
    }

    [Fact]
    public async Task ExpireCheckoutSession_StoresAnExpiredEventAndBlocksPayment()
    {
        var session = await CreateAsync(Guid.NewGuid());

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var gateway = scope.ServiceProvider.GetRequiredService<IPaymentGateway>();
            (await gateway.ExpireCheckoutSessionAsync(session.SessionId, CancellationToken)).IsSuccess.ShouldBeTrue();
            (await gateway.ExpireCheckoutSessionAsync(session.SessionId, CancellationToken)).Error.ShouldBe(PaymentGatewayErrors.CheckoutSessionNotOpen);
        }

        (await StoredEventsAsync()).ShouldHaveSingleItem().Type.ShouldBe(EventTypes.CheckoutSessionExpired);
        (await NoRedirectClient().PostAsync($"/dev/fake-checkout/pay?sessionId={session.SessionId}", content: null, CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Cancel_RedirectsToTheCancelledPage()
    {
        var orderId = Guid.NewGuid();
        var session = await CreateAsync(orderId);

        var response = await NoRedirectClient().PostAsync($"/dev/fake-checkout/cancel?sessionId={session.SessionId}", content: null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldBe(new Uri($"https://coachdili.test/checkout/cancelled?orderId={orderId}"));
        (await StoredEventsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task DevPage_IsNotMappedWithoutTheFakeGateway()
    {
        await using var real = Factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection([new("Stripe:UseFakeGateway", "false")])));

        var response = await CreateHttpsClient(real).PostAsync("/dev/fake-checkout/pay?sessionId=cs_fake_1", content: null, CancellationToken);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Redirect);
        (await response.Content.ReadAsStringAsync(CancellationToken)).ShouldNotContain("Fake checkout");
    }

    [Fact]
    public async Task Startup_FakeGatewayInProduction_Fails()
    {
        await using var production = Factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        var exception = Should.Throw<Exception>(() => production.CreateClient());

        exception.ToString().ShouldContain("Stripe:UseFakeGateway must not be enabled in Production");
    }

    private async Task<CheckoutSession> CreateAsync(Guid orderId, string productName = "10er-Abo")
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var gateway = scope.ServiceProvider.GetRequiredService<IPaymentGateway>().ShouldBeOfType<FakePaymentGateway>();
        var request = new CheckoutSessionRequest(
            orderId,
            new CheckoutCustomer(Guid.NewGuid(), "anna@example.com", "Anna Muster"),
            productName,
            Money.Create(120.50m, "CHF").Value,
            Language.De,
            DateTimeOffset.UtcNow.AddMinutes(30));
        return (await gateway.CreateCheckoutSessionAsync(request, CancellationToken)).Value;
    }

    private HttpClient NoRedirectClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

    private async Task<List<StripeEvent>> StoredEventsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().StripeEvents.AsNoTracking().ToListAsync(CancellationToken);
    }
}
