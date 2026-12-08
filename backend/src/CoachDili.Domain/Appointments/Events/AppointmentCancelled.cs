using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Appointments.Events;

/// <summary>A scheduled appointment was cancelled (in time or late).</summary>
public sealed record AppointmentCancelled(AppointmentId AppointmentId) : IDomainEvent;
