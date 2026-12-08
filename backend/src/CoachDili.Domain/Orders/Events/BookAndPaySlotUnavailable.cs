using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;

namespace CoachDili.Domain.Orders.Events;

/// <summary>
/// A book &amp; pay order was paid after its hold ended and the slot could not be confirmed (docs/domain.md §4.4):
/// the client keeps the credit and should rebook.
/// </summary>
public sealed record BookAndPaySlotUnavailable(OrderId OrderId, AppointmentId AppointmentId) : IDomainEvent;
