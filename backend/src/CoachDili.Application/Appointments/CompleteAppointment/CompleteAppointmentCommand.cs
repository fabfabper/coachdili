using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.CompleteAppointment;

public sealed record CompleteAppointmentCommand(Guid AppointmentId, uint Version) : ICommand;
