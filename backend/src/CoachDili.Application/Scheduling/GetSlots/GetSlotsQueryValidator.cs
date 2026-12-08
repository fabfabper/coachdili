using CoachDili.Domain.Appointments;
using CoachDili.Domain.Packages;
using FluentValidation;

namespace CoachDili.Application.Scheduling.GetSlots;

internal sealed class GetSlotsQueryValidator : AbstractValidator<GetSlotsQuery>
{
    public GetSlotsQueryValidator()
    {
        this.ValidRange(q => q.From, q => q.To);
        RuleFor(q => q.DurationMinutes)
            .InclusiveBetween(Package.MinSessionDurationMinutes, Package.MaxSessionDurationMinutes)
            .Must(minutes => minutes % Package.SessionDurationStepMinutes == 0)
            .WithErrorCode(AppointmentErrors.DurationInvalid);
    }
}
