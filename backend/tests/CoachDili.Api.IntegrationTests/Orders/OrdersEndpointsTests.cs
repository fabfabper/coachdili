using System.Net;
using System.Net.Http.Json;
using CoachDili.Api.Endpoints;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Common;
using CoachDili.Application.Me.GetShop;
using CoachDili.Application.Orders.GetOrders;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Orders;

public sealed class OrdersEndpointsTests(ApiFactory factory) : OrderTestBase(factory)
{
    [Fact]
    public async Task Shop_ListsOnlyActiveOnlineProductsInShopOrder()
    {
        var trainer = await SignInAsTrainerAsync();
        var second = await CreateProductAsync(trainer, "B", sortOrder: 2);
        var first = await CreateProductAsync(trainer, "A", sortOrder: 1, kind: PackageKind.SingleSession);
        await CreateProductAsync(trainer, "Trainer only", online: false);
        var inactive = await CreateProductAsync(trainer, "Old");
        await trainer.Http.PostAsync($"/api/trainer/packages/{inactive}/deactivate", content: null, CancellationToken);
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));

        var shop = await client.Http.GetFromJsonAsync<List<ShopItemDto>>("/api/me/shop", Json, CancellationToken);

        shop.ShouldNotBeNull().Select(p => p.Id).ShouldBe([first, second]);
        shop[0].ShouldBe(new ShopItemDto(first, PackageKind.SingleSession, "A", "Ten sessions", 1, 60, new MoneyDto(1000m, "CHF"), 180));
    }

    [Fact]
    public async Task ShopAndCreate_OnlinePaymentsDisabled_Return409()
    {
        var trainer = await SignInAsTrainerAsync();
        var product = await CreateProductAsync(trainer);
        await UpdateSettingsAsync(trainer, s => s.WithPayments(p => p with { OnlinePaymentsEnabled = false }));
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));

        var shop = await client.Http.GetAsync("/api/me/shop", CancellationToken);
        var order = await client.Http.PostAsJsonAsync("/api/me/orders", new CreateOrderRequest(product), Json, CancellationToken);

        shop.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(shop)).ShouldBe("Orders.OnlinePaymentsDisabled");
        order.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_ValidProduct_Returns201WithCheckoutUrlAndAPendingOrder()
    {
        var trainer = await SignInAsTrainerAsync();
        var product = await CreateProductAsync(trainer);
        var clientId = await CreateClientAsync(trainer);
        var client = await SignInAsClientAsync(clientId);

        var response = await client.Http.PostAsJsonAsync("/api/me/orders", new CreateOrderRequest(product), Json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<Application.Orders.CreateOrder.CreateOrderResponse>(Json, CancellationToken)).ShouldNotBeNull();
        response.Headers.Location.ShouldBe(new Uri($"/api/me/orders/{created.OrderId}", UriKind.Relative));
        created.CheckoutUrl.AbsolutePath.ShouldBe("/dev/fake-checkout");

        var order = await GetOrderAsync(client, created.OrderId);
        (order.Status, order.Purpose, order.ProductName, order.Amount, order.PaidAt, order.ClientPackageId)
            .ShouldBe((OrderStatus.Pending, OrderPurpose.BuyProduct, "10er-Abo", new MoneyDto(1000m, "CHF"), (DateTimeOffset?)null, (Guid?)null));
        // Default Payments.CheckoutTimeoutMinutes = 30.
        (order.ExpiresAt - order.CreatedAt).TotalMinutes.ShouldBe(30, tolerance: 0.1);
        (await LoadOrderAsync(created.OrderId)).StripeCheckoutSessionId.ShouldStartWith("cs_fake_");
    }

    [Fact]
    public async Task Create_ProductNotAvailableOnline_Returns422()
    {
        var trainer = await SignInAsTrainerAsync();
        var product = await CreateProductAsync(trainer, online: false);
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));

        var response = await client.Http.PostAsJsonAsync("/api/me/orders", new CreateOrderRequest(product), Json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("Orders.ProductNotAvailable");
    }

    [Fact]
    public async Task Create_UnknownProduct_Returns404()
    {
        var trainer = await SignInAsTrainerAsync();
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));

        var response = await client.Http.PostAsJsonAsync("/api/me/orders", new CreateOrderRequest(Guid.NewGuid()), Json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(response)).ShouldBe("Packages.NotFound");
    }

    [Fact]
    public async Task Create_ProviderUnavailable_Returns503AndSavesNothing()
    {
        var trainer = await SignInAsTrainerAsync();
        var product = await CreateProductAsync(trainer);
        var clientId = await CreateClientAsync(trainer);
        var gateway = Substitute.For<IPaymentGateway>();
        gateway.CreateCheckoutSessionAsync(Arg.Any<CheckoutSessionRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<CheckoutSession>(PaymentGatewayErrors.ProviderUnavailable));
        await using var host = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPaymentGateway>();
            services.AddScoped(_ => gateway);
        }));
        var client = await SignInAsClientAsync(clientId, host);

        var response = await client.Http.PostAsJsonAsync("/api/me/orders", new CreateOrderRequest(product), Json, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await CodeAsync(response)).ShouldBe("Payments.ProviderUnavailable");
        (await QueryAsync(db => db.Orders.CountAsync(CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task GetOrder_OfAnotherClient_Returns404()
    {
        var trainer = await SignInAsTrainerAsync();
        var product = await CreateProductAsync(trainer);
        var anna = await SignInAsClientAsync(await CreateClientAsync(trainer, "anna@example.com"));
        var bea = await SignInAsClientAsync(await CreateClientAsync(trainer, "bea@example.com"));
        var order = await CreateOrderAsync(anna, product);

        var get = await bea.Http.GetAsync($"/api/me/orders/{order.OrderId}", CancellationToken);
        var cancel = await bea.Http.PostAsync($"/api/me/orders/{order.OrderId}/cancel", content: null, CancellationToken);

        get.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        cancel.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetOrderAsync(anna, order.OrderId)).Status.ShouldBe(OrderStatus.Pending);
    }

    [Fact]
    public async Task Cancel_Pending_CancelsTheOrderAndExpiresTheCheckoutIdempotently()
    {
        var trainer = await SignInAsTrainerAsync();
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));
        var order = await CreateOrderAsync(client, await CreateProductAsync(trainer));

        (await client.Http.PostAsync($"/api/me/orders/{order.OrderId}/cancel", content: null, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.Http.PostAsync($"/api/me/orders/{order.OrderId}/cancel", content: null, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(OrderStatus.Cancelled);
        // The fake checkout was expired; its webhook leaves the cancelled order unchanged.
        (await ProcessInboxAsync()).ShouldBe(1);
        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task Cancel_PaidOrder_Returns409()
    {
        var trainer = await SignInAsTrainerAsync();
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));
        var order = await CreateOrderAsync(client, await CreateProductAsync(trainer));
        await PayAsync(order);
        await ProcessInboxAsync();

        var response = await client.Http.PostAsync($"/api/me/orders/{order.OrderId}/cancel", content: null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("Orders.NotPending");
    }

    [Fact]
    public async Task Cancel_CheckoutAlreadyCompletedAtTheProvider_Returns409AndKeepsTheOrderPending()
    {
        var trainer = await SignInAsTrainerAsync();
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));
        var order = await CreateOrderAsync(client, await CreateProductAsync(trainer));
        await PayAsync(order);

        var response = await client.Http.PostAsync($"/api/me/orders/{order.OrderId}/cancel", content: null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(OrderStatus.Pending);
        await ProcessInboxAsync();
        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(OrderStatus.Paid);
    }

    [Fact]
    public async Task TrainerList_FiltersByStatusClientAndDate()
    {
        var trainer = await SignInAsTrainerAsync();
        var product = await CreateProductAsync(trainer);
        var annaId = await CreateClientAsync(trainer, "anna@example.com");
        var anna = await SignInAsClientAsync(annaId);
        var bea = await SignInAsClientAsync(await CreateClientAsync(trainer, "bea@example.com"));
        var paid = await CreateOrderAsync(anna, product);
        await PayAsync(paid);
        await ProcessInboxAsync();
        var pending = await CreateOrderAsync(anna, product);
        var beas = await CreateOrderAsync(bea, product);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        (await ListAsync(trainer, "")).Items.Select(o => o.Id).ShouldBe([beas.OrderId, pending.OrderId, paid.OrderId]);
        (await ListAsync(trainer, "?status=Paid")).Items.ShouldHaveSingleItem().Id.ShouldBe(paid.OrderId);
        (await ListAsync(trainer, $"?clientId={annaId}")).TotalCount.ShouldBe(2);
        (await ListAsync(trainer, $"?from={today.AddDays(-1):yyyy-MM-dd}&to={today.AddDays(1):yyyy-MM-dd}")).TotalCount.ShouldBe(3);
        (await ListAsync(trainer, $"?to={today.AddDays(-2):yyyy-MM-dd}")).TotalCount.ShouldBe(0);
        var item = (await ListAsync(trainer, "?status=Paid")).Items.Single();
        (item.ClientFirstName, item.ClientLastName, item.ProductName, item.Amount).ShouldBe(("Anna", "Muster", "10er-Abo", new MoneyDto(1000m, "CHF")));
        item.PaidAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task TrainerList_FromAfterTo_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.GetAsync("/api/trainer/orders?from=2027-01-02&to=2027-01-01", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("GET", "/api/me/shop")]
    [InlineData("POST", "/api/me/orders")]
    [InlineData("GET", "/api/me/orders/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/me/orders/00000000-0000-0000-0000-000000000001/cancel")]
    public async Task ClientEndpoints_RequireTheClientRole(string method, string path)
    {
        (await SendAsync(CreateHttpsClient(), method, path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SendAsync((await SignInAsTrainerAsync()).Http, method, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TrainerList_RequiresTheTrainerRole()
    {
        (await CreateHttpsClient().GetAsync("/api/trainer/orders", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var client = await SignInAsClientAsync(Guid.NewGuid());
        (await client.Http.GetAsync("/api/trainer/orders", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<PagedList<OrderListItemDto>> ListAsync(TestUser trainer, string queryString) =>
        (await trainer.Http.GetFromJsonAsync<PagedList<OrderListItemDto>>("/api/trainer/orders" + queryString, Json, CancellationToken)).ShouldNotBeNull();

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "POST" ? JsonContent.Create(new { }) : null,
        };
        return await http.SendAsync(request, CancellationToken);
    }
}
