using CoachDili.Application.Abstractions.Paging;
using FluentValidation;

namespace CoachDili.Application.Orders.GetOrders;

internal sealed class GetOrdersQueryValidator : AbstractValidator<GetOrdersQuery>
{
    public const string StatusInvalid = "Orders.StatusInvalid";
    public const string DateRangeInvalid = "Orders.DateRangeInvalid";

    public GetOrdersQueryValidator()
    {
        RuleFor(q => q.Status).IsInEnum().WithErrorCode(StatusInvalid);
        RuleFor(q => q.To)
            .Must((query, to) => query.From is null || to is null || query.From <= to)
            .WithErrorCode(DateRangeInvalid);
        RuleFor(q => q.Page).ValidPage();
        RuleFor(q => q.PageSize).ValidPageSize();
    }
}
