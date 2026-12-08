using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.CancelAppointment;

/// <summary>The trainer cancels; the credit is released.</summary>
public sealed record CancelAppointmentCommand(Guid AppointmentId, string? Reason, uint Version) : ICommand;
