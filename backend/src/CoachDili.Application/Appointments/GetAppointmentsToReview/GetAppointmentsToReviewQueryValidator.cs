using CoachDili.Application.Abstractions.Paging;
using FluentValidation;

namespace CoachDili.Application.Appointments.GetAppointmentsToReview;

internal sealed class GetAppointmentsToReviewQueryValidator : AbstractValidator<GetAppointmentsToReviewQuery>
{
    public GetAppointmentsToReviewQueryValidator()
    {
        RuleFor(q => q.Page).ValidPage();
        RuleFor(q => q.PageSize).ValidPageSize();
    }
}
