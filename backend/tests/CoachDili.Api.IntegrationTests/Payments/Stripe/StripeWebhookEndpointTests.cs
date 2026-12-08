using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Api.IntegrationTests.TestUtilities.Payments;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Stripe;

namespace CoachDili.Api.IntegrationTests.Payments.Stripe;

public sealed class StripeWebhookEndpointTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _webhook = "/api/webhooks/stripe";

    [Fact]
    public async Task Post_ValidSignature_Returns200AndStoresTheRawEvent()
    {
        var payload = StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid(), eventId: "evt_1");

        var response = await PostAsync(CreateHttpsClient(), payload, StripeTestEvents.Sign(payload));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = (await StoredEventsAsync()).ShouldHaveSingleItem();
        (stored.EventId, stored.Type, stored.Payload).ShouldBe(("evt_1", EventTypes.CheckoutSessionCompleted, payload));
        (stored.ProcessedAt, stored.FailedAt).ShouldBe((null, null));
    }

    [Fact]
    public async Task Post_SameEventTwice_StoresItOnce()
    {
        var payload = StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid(), eventId: "evt_1");
        var http = CreateHttpsClient();

        (await PostAsync(http, payload, StripeTestEvents.Sign(payload))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PostAsync(http, payload, StripeTestEvents.Sign(payload))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await StoredEventsAsync()).Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("tampered")]
    [InlineData("wrong-secret")]
    [InlineData("too-old")]
    [InlineData("missing")]
    public async Task Post_InvalidSignature_Returns400AndStoresNothing(string variant)
    {
        var payload = StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid());
        var signature = variant switch
        {
            "tampered" => StripeTestEvents.Sign(payload.Replace("12000", "1", StringComparison.Ordinal)),
            "wrong-secret" => StripeTestEvents.Sign(payload, secret: "whsec_other"),
            "too-old" => StripeTestEvents.Sign(payload, timestamp: DateTimeOffset.UtcNow.AddMinutes(-10)),
            _ => null,
        };

        var response = await PostAsync(CreateHttpsClient(), payload, signature);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeAsync(response)).ShouldBe("Payments.WebhookSignatureInvalid");
        (await StoredEventsAsync()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"object":"event"}""")]
    public async Task Post_SignedButNotAnEvent_Returns400(string payload)
    {
        var response = await PostAsync(CreateHttpsClient(), payload, StripeTestEvents.Sign(payload));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeAsync(response)).ShouldBe("Payments.WebhookPayloadInvalid");
        (await StoredEventsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Post_WebhookSecretNotConfigured_Returns503()
    {
        await using var unconfigured = Factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection([new("Stripe:WebhookSecret", "")])));
        var payload = StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid());

        var response = await PostAsync(CreateHttpsClient(unconfigured), payload, StripeTestEvents.Sign(payload));

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await CodeAsync(response)).ShouldBe("Payments.ProviderUnavailable");
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient http, string payload, string? signature)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _webhook)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        if (signature is not null)
        {
            request.Headers.Add("Stripe-Signature", signature);
        }

        return await http.SendAsync(request, CancellationToken);
    }

    private async Task<List<CoachDili.Infrastructure.Payments.StripeEvent>> StoredEventsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().StripeEvents.AsNoTracking().ToListAsync(CancellationToken);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString();
}
