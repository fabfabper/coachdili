using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Orders.GetMyOrder;

public sealed record GetMyOrderQuery(Guid OrderId) : IQuery<MyOrderDto>;
