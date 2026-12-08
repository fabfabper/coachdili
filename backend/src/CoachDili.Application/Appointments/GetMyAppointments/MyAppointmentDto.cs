using CoachDili.Domain.Appointments;

namespace CoachDili.Application.Appointments.GetMyAppointments;

/// <summary>Client view of an own appointment.</summary>
/// <param name="End">Exclusive.</param>
/// <param name="FreeCancellationUntil">
/// Until then a cancellation releases the credit (<c>Scheduling.CancellationDeadlineHours</c> before the start, current setting).
/// </param>
public sealed record MyAppointmentDto(
    Guid Id,
    DateTimeOffset Start,
    DateTimeOffset End,
    AppointmentStatus Status,
    string? PackageName,
    string? Location,
    DateTimeOffset? HoldExpiresAt,
    DateTimeOffset FreeCancellationUntil,
    DateTimeOffset? CancelledAt,
    AppointmentParty? CancelledBy,
    string? CancellationReason);
