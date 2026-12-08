using CoachDili.Application.Common;
using CoachDili.Domain.Orders;

namespace CoachDili.Application.Orders.GetOrders;

public sealed record OrderListItemDto(
    Guid Id,
    Guid ClientId,
    string ClientFirstName,
    string ClientLastName,
    OrderPurpose Purpose,
    string ProductName,
    MoneyDto Amount,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? PaidAt);
