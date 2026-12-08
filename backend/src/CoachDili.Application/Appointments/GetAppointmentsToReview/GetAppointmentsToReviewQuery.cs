using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;

namespace CoachDili.Application.Appointments.GetAppointmentsToReview;

/// <summary>Scheduled appointments that have started: the trainer marks them completed or no-show. Oldest first.</summary>
public sealed record GetAppointmentsToReviewQuery(int Page = 1, int PageSize = Paging.DefaultPageSize)
    : IQuery<PagedList<AppointmentDto>>;
