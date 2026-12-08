using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;

namespace CoachDili.Application.Appointments.GetMyAppointments;

/// <summary>
/// The signed-in client's appointments. <paramref name="Upcoming"/>: scheduled appointments and payment holds that have
/// not ended, soonest first; otherwise all others (past and cancelled), newest first. Expired holds are left out.
/// </summary>
public sealed record GetMyAppointmentsQuery(bool Upcoming = true, int Page = 1, int PageSize = Paging.DefaultPageSize)
    : IQuery<PagedList<MyAppointmentDto>>;
