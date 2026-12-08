using CoachDili.Domain.Scheduling;
using FluentValidation;

namespace CoachDili.Application.Scheduling.UpdateAvailability;

// Per-rule checks (times, overlaps) are done by WeeklyAvailability.Replace.
internal sealed class UpdateAvailabilityCommandValidator : AbstractValidator<UpdateAvailabilityCommand>
{
    public UpdateAvailabilityCommandValidator()
    {
        RuleFor(c => c.Rules).NotNull().WithErrorCode(AvailabilityErrors.RulesRequired);
        RuleForEach(c => c.Rules).NotNull().WithErrorCode(AvailabilityErrors.RulesRequired);
    }
}
