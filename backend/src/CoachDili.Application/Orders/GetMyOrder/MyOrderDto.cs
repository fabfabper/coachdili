using CoachDili.Application.Common;
using CoachDili.Domain.Orders;

namespace CoachDili.Application.Orders.GetMyOrder;

/// <summary>Client view of an own order (polled by the checkout success page).</summary>
/// <param name="ClientPackageId">The package created when the order was paid.</param>
public sealed record MyOrderDto(
    Guid Id,
    OrderPurpose Purpose,
    string ProductName,
    MoneyDto Amount,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? PaidAt,
    Guid? ClientPackageId);
