using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.CancelAppointmentLate;

/// <summary>The trainer records a late cancellation; the credit stays used.</summary>
public sealed record CancelAppointmentLateCommand(Guid AppointmentId, string? Reason, uint Version) : ICommand;
