using CoachDili.Application.Abstractions.Paging;
using FluentValidation;

namespace CoachDili.Application.Appointments.GetMyAppointments;

internal sealed class GetMyAppointmentsQueryValidator : AbstractValidator<GetMyAppointmentsQuery>
{
    public GetMyAppointmentsQueryValidator()
    {
        RuleFor(q => q.Page).ValidPage();
        RuleFor(q => q.PageSize).ValidPageSize();
    }
}
