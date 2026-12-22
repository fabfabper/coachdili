using FluentValidation;

namespace CoachDili.Application.Scheduling.GetAvailabilityWindows;

internal sealed class GetAvailabilityWindowsQueryValidator : AbstractValidator<GetAvailabilityWindowsQuery>
{
    public GetAvailabilityWindowsQueryValidator()
    {
        this.ValidRange(q => q.From, q => q.To);
    }
}
