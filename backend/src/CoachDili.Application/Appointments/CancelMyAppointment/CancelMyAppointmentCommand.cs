using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.CancelMyAppointment;

/// <summary>
/// The signed-in client cancels an own appointment: before the cancellation deadline the credit is released,
/// afterwards it is used (late cancellation).
/// </summary>
public sealed record CancelMyAppointmentCommand(Guid AppointmentId, string? Reason) : ICommand;
