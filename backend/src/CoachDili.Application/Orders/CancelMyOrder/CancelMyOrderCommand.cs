using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Orders.CancelMyOrder;

/// <summary>The client left the checkout: the session is expired at the provider and the order cancelled.</summary>
public sealed record CancelMyOrderCommand(Guid OrderId) : ICommand;
