using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.MarkAppointmentNoShow;

public sealed record MarkAppointmentNoShowCommand(Guid AppointmentId, uint Version) : ICommand;
