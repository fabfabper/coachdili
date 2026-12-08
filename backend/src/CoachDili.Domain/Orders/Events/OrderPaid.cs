using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;

namespace CoachDili.Domain.Orders.Events;

public sealed record OrderPaid(OrderId OrderId, ClientId ClientId) : IDomainEvent;
