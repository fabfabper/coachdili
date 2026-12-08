using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Appointments.Events;

/// <summary>An appointment became scheduled: created by trainer or client, or a book &amp; pay payment was confirmed.</summary>
public sealed record AppointmentBooked(AppointmentId AppointmentId) : IDomainEvent;
