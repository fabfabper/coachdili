using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Common;

namespace CoachDili.Domain.Settings;

public sealed record PracticeInfo
{
    public const int NameMaxLength = 100;
    public const string DefaultName = "CoachDili";
    public const string DefaultTimeZone = "Europe/Zurich";
    public const string DefaultCurrency = "CHF";

    /// <summary>Currencies offered for now; all are supported by Stripe.</summary>
    public static readonly IReadOnlyList<string> SupportedCurrencies = ["CHF", "EUR", "USD", "GBP"];

    private PracticeInfo(string name, string? contactEmail, string timeZone, string currency, Language defaultLanguage)
    {
        Name = name;
        ContactEmail = contactEmail;
        TimeZone = timeZone;
        Currency = currency;
        DefaultLanguage = defaultLanguage;
    }

    public string Name { get; }

    /// <summary>Normalized email; null until the trainer sets one (and no seed email was configured).</summary>
    public string? ContactEmail { get; }

    /// <summary>IANA time zone ID, e.g. <c>Europe/Zurich</c>.</summary>
    public string TimeZone { get; }

    /// <summary>ISO 4217 code.</summary>
    public string Currency { get; }

    public Language DefaultLanguage { get; }

    public static PracticeInfo Default(string? contactEmail)
    {
        var email = Email.Create(contactEmail);
        return new(DefaultName, email.IsSuccess ? email.Value.Value : null, DefaultTimeZone, DefaultCurrency, Language.De);
    }

    public static Result<PracticeInfo> Create(string? name, string? contactEmail, string? timeZone, string? currency, string? defaultLanguage)
    {
        var errors = new FieldErrors("practice");

        var trimmedName = name?.Trim() ?? string.Empty;
        errors.Require(trimmedName.Length > 0, "name", SettingsErrors.NameRequired)
            .Require(trimmedName.Length <= NameMaxLength, "name", SettingsErrors.NameTooLong);

        string? email = null;
        if (!string.IsNullOrWhiteSpace(contactEmail))
        {
            var emailResult = Email.Create(contactEmail);
            if (emailResult.IsSuccess)
            {
                email = emailResult.Value.Value;
            }
            else
            {
                errors.Add("contactEmail", emailResult.Error.Code);
            }
        }

        var zone = timeZone?.Trim() ?? string.Empty;
        errors.Require(zone.Length > 0 && TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _), "timeZone", SettingsErrors.TimeZoneInvalid);

        var code = currency?.Trim().ToUpperInvariant() ?? string.Empty;
        errors.Require(SupportedCurrencies.Contains(code), "currency", SettingsErrors.CurrencyUnsupported);

        var language = LanguageCodes.FromCode(defaultLanguage);
        errors.Require(language is not null, "defaultLanguage", SettingsErrors.LanguageInvalid);

        return errors.HasErrors
            ? errors.ToError()
            : new PracticeInfo(trimmedName, email, zone, code, language!.Value);
    }
}
