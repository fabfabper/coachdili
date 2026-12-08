using CoachDili.Application.Abstractions.Paging;
using FluentValidation;

namespace CoachDili.Application.Payments.GetClientPayments;

internal sealed class GetClientPaymentsQueryValidator : AbstractValidator<GetClientPaymentsQuery>
{
    public GetClientPaymentsQueryValidator()
    {
        RuleFor(q => q.Page).ValidPage();
        RuleFor(q => q.PageSize).ValidPageSize();
    }
}
