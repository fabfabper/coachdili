using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Payments;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class PaymentEventFailedEmailTemplate : IEmailTemplate<PaymentEventFailedEmail>
{
    public EmailContent Render(PaymentEventFailedEmail model, Language language) => language switch
    {
        Language.En => EmailLayout.Compose(
            language,
            "A payment needs your attention",
            [
                "CoachDili could not process a notification from Stripe automatically.",
                $"Stripe event: {model.EventId} ({model.EventType})",
                $"Reason: {model.Error}",
                "Please check the payment in the Stripe Dashboard and, if needed, record or correct it in CoachDili.",
            ]),
        _ => EmailLayout.Compose(
            language,
            "Eine Zahlung braucht deine Aufmerksamkeit",
            [
                "CoachDili konnte eine Benachrichtigung von Stripe nicht automatisch verarbeiten.",
                $"Stripe-Ereignis: {model.EventId} ({model.EventType})",
                $"Grund: {model.Error}",
                "Bitte prüfe die Zahlung im Stripe-Dashboard und erfasse oder korrigiere sie bei Bedarf in CoachDili.",
            ]),
    };
}
