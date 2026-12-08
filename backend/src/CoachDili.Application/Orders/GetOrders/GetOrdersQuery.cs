using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Domain.Orders;

namespace CoachDili.Application.Orders.GetOrders;

/// <summary>Online orders for the trainer, newest first.</summary>
/// <param name="From">First day (practice time zone) of the order date, inclusive.</param>
/// <param name="To">Last day (practice time zone) of the order date, inclusive.</param>
public sealed record GetOrdersQuery(
    OrderStatus? Status = null,
    Guid? ClientId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize) : IQuery<PagedList<OrderListItemDto>>;
