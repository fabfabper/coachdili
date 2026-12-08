using CoachDili.Application.Abstractions.Paging;
using FluentValidation;

namespace CoachDili.Application.Scheduling.GetTimeOffs;

internal sealed class GetTimeOffsQueryValidator : AbstractValidator<GetTimeOffsQuery>
{
    public GetTimeOffsQueryValidator()
    {
        RuleFor(q => q.Page).ValidPage();
        RuleFor(q => q.PageSize).ValidPageSize();
    }
}
