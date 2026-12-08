using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.RescheduleAppointment;

/// <param name="AllowRuleOverride">Ignore the buffer, the availability and time off (never a real overlap).</param>
public sealed record RescheduleAppointmentCommand(Guid AppointmentId, DateTimeOffset Start, uint Version, bool AllowRuleOverride) : ICommand;
