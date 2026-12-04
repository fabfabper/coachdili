using CoachDili.Application.Abstractions.Paging;
using FluentValidation;

namespace CoachDili.Application.Clients.GetClients;

internal sealed class GetClientsQueryValidator : AbstractValidator<GetClientsQuery>
{
    public const int SearchMaxLength = 100;
    public const string SearchTooLong = "Clients.SearchTooLong";
    public const string StatusInvalid = "Clients.StatusInvalid";

    public GetClientsQueryValidator()
    {
        RuleFor(q => q.Search).MaximumLength(SearchMaxLength).WithErrorCode(SearchTooLong);
        RuleFor(q => q.Status).IsInEnum().WithErrorCode(StatusInvalid);
        RuleFor(q => q.Sort)
            .Must(sort => sort is null || GetClientsQueryHandler.SortOptions.Contains(sort))
            .WithErrorCode(Paging.SortInvalid);
        RuleFor(q => q.Page).ValidPage();
        RuleFor(q => q.PageSize).ValidPageSize();
    }
}
