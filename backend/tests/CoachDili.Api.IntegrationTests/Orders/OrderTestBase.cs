using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Api.IntegrationTests.TestUtilities.Payments;
using CoachDili.Application.Orders.CreateOrder;
using CoachDili.Application.Orders.GetMyOrder;
using CoachDili.Application.Settings.GetPracticeSettings;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Orders;

/// <summary>Helpers for online purchase tests: products, clients, orders, webhooks and the inbox processor.</summary>
public abstract class OrderTestBase(ApiFactory factory) : IntegrationTestBase(factory)
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    protected static async Task<Guid> CreateClientAsync(TestUser trainer, string email = "anna@example.com")
    {
        var response = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/clients", new CreateClientRequest("Anna", "Muster", email, null, null, "en", "Knee"), CancellationToken);
        return await ReadIdAsync(response);
    }

    protected static async Task<Guid> CreateProductAsync(
        TestUser trainer,
        string name = "10er-Abo",
        bool online = true,
        int sortOrder = 0,
        PackageKind kind = PackageKind.Package)
    {
        var request = new CreatePackageRequest(kind, name, "Ten sessions", kind == PackageKind.SingleSession ? 1 : 10, 60, 1000m, 180, online, sortOrder);
        return await ReadIdAsync(await trainer.Http.PostAsJsonAsync("/api/trainer/packages", request, Json, CancellationToken));
    }

    protected static async Task<CreateOrderResponse> CreateOrderAsync(TestUser client, Guid packageId)
    {
        var response = await client.Http.PostAsJsonAsync("/api/me/orders", new CreateOrderRequest(packageId), Json, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CreateOrderResponse>(Json, CancellationToken)).ShouldNotBeNull();
    }

    protected static async Task<MyOrderDto> GetOrderAsync(TestUser client, Guid orderId) =>
        (await client.Http.GetFromJsonAsync<MyOrderDto>($"/api/me/orders/{orderId}", Json, CancellationToken)).ShouldNotBeNull();

    /// <summary>Pays through the fake checkout page, like a client would.</summary>
    protected async Task PayAsync(CreateOrderResponse order)
    {
        var http = Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });
        var response = await http.PostAsync(
            order.CheckoutUrl.PathAndQuery.Replace("?", "/pay?", StringComparison.Ordinal), content: null, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    protected async Task<HttpResponseMessage> PostWebhookAsync(string payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/stripe")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Stripe-Signature", StripeTestEvents.Sign(payload));
        var response = await CreateHttpsClient().SendAsync(request, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return response;
    }

    protected async Task<int> ProcessInboxAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<StripeEventProcessor>().ProcessOnceAsync(CancellationToken);
    }

    private protected async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected Task<Order> LoadOrderAsync(Guid orderId)
    {
        var id = OrderId.From(orderId);
        return QueryAsync(db => db.Orders.AsNoTracking().SingleAsync(o => o.Id == id, CancellationToken));
    }

    private protected async Task<List<EmailPayload>> QueuedEmailsAsync()
    {
        var payloads = await QueryAsync(db => db.OutboxMessages.OrderBy(m => m.CreatedAt).Select(m => m.Payload).ToListAsync(CancellationToken));
        return [.. payloads.Select(p => JsonSerializer.Deserialize<EmailPayload>(p)!)];
    }

    protected static async Task UpdateSettingsAsync(TestUser trainer, Func<PracticeSettingsRequestBuilder, PracticeSettingsRequestBuilder> change)
    {
        var current = await trainer.Http.GetFromJsonAsync<PracticeSettingsDetailsDto>("/api/trainer/settings", Json, CancellationToken);
        var response = await trainer.Http.PutAsJsonAsync(
            "/api/trainer/settings", change(new PracticeSettingsRequestBuilder()).Build(current!.Version), Json, CancellationToken);
        response.IsSuccessStatusCode.ShouldBeTrue();
    }

    protected static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString();

    protected static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }
}
