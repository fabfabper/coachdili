using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error ProductNotAvailable =
        Error.Problem("Orders.ProductNotAvailable", "The product is not available for online purchase.");

    public static readonly Error OnlinePaymentsDisabled =
        Error.Conflict("Orders.OnlinePaymentsDisabled", "Online payments are currently disabled.");

    public static readonly Error NotPending = Error.Conflict("Orders.NotPending", "The order is no longer pending.");

    public static readonly Error AlreadyPaid = Error.Conflict("Orders.AlreadyPaid", "The order is already paid.");

    public static readonly Error AmountMismatch = Error.Problem(
        "Orders.AmountMismatch",
        "The amount confirmed by the payment provider does not match the order.");

    public static Error NotFound(Guid id) => Error.NotFound("Orders.NotFound", $"Order '{id}' was not found.");

    public static Error SessionNotFound(string sessionId) =>
        Error.NotFound("Orders.NotFound", $"No order for checkout session '{sessionId}' was found.");
}
