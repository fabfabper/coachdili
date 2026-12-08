using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.GetAppointments;

/// <summary>
/// Calendar: appointments that intersect the days <paramref name="From"/>–<paramref name="To"/> (practice time zone,
/// inclusive), ordered by start. Expired payment holds are left out.
/// </summary>
public sealed record GetAppointmentsQuery(DateOnly? From, DateOnly? To, Guid? ClientId = null) : IQuery<IReadOnlyList<AppointmentDto>>;
