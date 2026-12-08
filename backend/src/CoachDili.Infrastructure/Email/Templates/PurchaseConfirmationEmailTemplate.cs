using System.Globalization;
using CoachDili.Application.Orders.SendPurchaseConfirmation;
using CoachDili.Domain.Common;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class PurchaseConfirmationEmailTemplate(IOptions<AppOptions> appOptions) : IEmailTemplate<PurchaseConfirmationEmail>
{
    private static readonly CultureInfo _german = CultureInfo.GetCultureInfo("de-CH");
    private static readonly CultureInfo _english = CultureInfo.GetCultureInfo("en-GB");

    public EmailContent Render(PurchaseConfirmationEmail model, Language language)
    {
        var link = appOptions.Value.BuildUrl("/client/packages");
        var culture = language == Language.En ? _english : _german;
        var amount = $"{model.Amount.Currency} {model.Amount.Amount.ToString("N2", culture)}";
        var validUntil = model.ValidUntil?.ToString(language == Language.En ? "d MMMM yyyy" : "d. MMMM yyyy", culture);

        return language switch
        {
            Language.En => EmailLayout.Compose(
                language,
                "Thank you for your purchase",
                [
                    $"Hello {model.FirstName}",
                    $"Thank you for buying \"{model.ProductName}\". We have received your payment of {amount}.",
                    validUntil is null
                        ? $"You can now book {Sessions(model.SessionCount, language)}. They do not expire."
                        : $"You can now book {Sessions(model.SessionCount, language)} until {validUntil}.",
                ],
                new EmailButton("Show my packages", link)),
            _ => EmailLayout.Compose(
                language,
                "Danke für deinen Kauf",
                [
                    $"Hallo {model.FirstName}",
                    $"Danke für deinen Kauf von «{model.ProductName}». Wir haben deine Zahlung von {amount} erhalten.",
                    validUntil is null
                        ? $"Du kannst jetzt {Sessions(model.SessionCount, language)} buchen. Sie laufen nicht ab."
                        : $"Du kannst jetzt bis am {validUntil} {Sessions(model.SessionCount, language)} buchen.",
                ],
                new EmailButton("Meine Abos anzeigen", link)),
        };
    }

    private static string Sessions(int count, Language language) => (count, language) switch
    {
        (1, Language.En) => "1 session",
        (_, Language.En) => $"{count} sessions",
        (1, _) => "1 Einheit",
        _ => $"{count} Einheiten",
    };
}
