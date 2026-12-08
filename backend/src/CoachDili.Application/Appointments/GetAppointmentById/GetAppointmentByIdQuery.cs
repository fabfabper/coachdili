using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.GetAppointmentById;

public sealed record GetAppointmentByIdQuery(Guid AppointmentId) : IQuery<AppointmentDto>;
