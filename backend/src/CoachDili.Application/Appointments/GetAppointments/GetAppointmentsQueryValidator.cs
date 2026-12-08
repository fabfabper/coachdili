using CoachDili.Application.Scheduling;
using FluentValidation;

namespace CoachDili.Application.Appointments.GetAppointments;

internal sealed class GetAppointmentsQueryValidator : AbstractValidator<GetAppointmentsQuery>
{
    public GetAppointmentsQueryValidator() => this.ValidRange(q => q.From, q => q.To);
}
