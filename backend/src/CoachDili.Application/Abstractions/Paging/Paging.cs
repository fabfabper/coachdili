using FluentValidation;

namespace CoachDili.Application.Abstractions.Paging;

public static class Paging
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public const string PageInvalid = "Common.PageInvalid";
    public const string PageSizeInvalid = "Common.PageSizeInvalid";
    public const string SortInvalid = "Common.SortInvalid";

    public static IRuleBuilderOptions<T, int> ValidPage<T>(this IRuleBuilder<T, int> rule) =>
        rule.GreaterThanOrEqualTo(1).WithErrorCode(PageInvalid);

    public static IRuleBuilderOptions<T, int> ValidPageSize<T>(this IRuleBuilder<T, int> rule) =>
        rule.InclusiveBetween(1, MaxPageSize).WithErrorCode(PageSizeInvalid);
}
