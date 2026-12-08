using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Orders.CreateOrder;

/// <summary>The signed-in client buys a product online (Stripe Checkout).</summary>
public sealed record CreateOrderCommand(Guid PackageId) : ICommand<CreateOrderResponse>;

/// <param name="CheckoutUrl">Where the client is redirected to pay.</param>
public sealed record CreateOrderResponse(Guid OrderId, Uri CheckoutUrl);
