using CoachDili.Domain.Common;
using FluentValidation;

namespace CoachDili.Application.Clients;

internal static class ClientLanguage
{
    public const string Invalid = "Clients.LanguageInvalid";

    /// <summary><c>de</c> or <c>en</c>; null/empty passes (use <c>NotEmpty</c> where it is required).</summary>
    public static IRuleBuilderOptions<T, string?> ValidLanguage<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(code => string.IsNullOrEmpty(code) || LanguageCodes.FromCode(code) is not null).WithErrorCode(Invalid);
}
