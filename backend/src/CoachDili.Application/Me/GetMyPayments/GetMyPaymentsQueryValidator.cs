using CoachDili.Application.Abstractions.Paging;
using FluentValidation;

namespace CoachDili.Application.Me.GetMyPayments;

internal sealed class GetMyPaymentsQueryValidator : AbstractValidator<GetMyPaymentsQuery>
{
    public GetMyPaymentsQueryValidator()
    {
        RuleFor(q => q.Page).ValidPage();
        RuleFor(q => q.PageSize).ValidPageSize();
    }
}
