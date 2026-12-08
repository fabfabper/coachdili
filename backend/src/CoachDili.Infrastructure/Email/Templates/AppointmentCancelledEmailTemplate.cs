using CoachDili.Application.Appointments.Notifications;
using CoachDili.Domain.Common;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class AppointmentCancelledEmailTemplate(IOptions<AppOptions> appOptions) : IEmailTemplate<AppointmentCancelledEmail>
{
    public EmailContent Render(AppointmentCancelledEmail model, Language language)
    {
        var link = appOptions.Value.BuildUrl("/client/appointments");
        var when = AppointmentTimeFormat.Period(model.Start, model.End, model.TimeZone, language);

        return language switch
        {
            Language.En => EmailLayout.Compose(
                language,
                "Your appointment was cancelled",
                [
                    $"Hello {model.FirstName}",
                    model.CancelledByTrainer
                        ? $"Your trainer has cancelled your appointment on {when}."
                        : $"Your appointment on {when} is cancelled.",
                    .. model.Reason is null ? Array.Empty<string>() : [$"Reason: {model.Reason}"],
                    model.CreditUsed
                        ? "As it was cancelled after the cancellation deadline, the session is used."
                        : "The session has been credited back to you, so you can book a new appointment.",
                ],
                new EmailButton("Show my appointments", link)),
            _ => EmailLayout.Compose(
                language,
                "Dein Termin wurde abgesagt",
                [
                    $"Hallo {model.FirstName}",
                    model.CancelledByTrainer
                        ? $"Dein Trainer hat deinen Termin am {when} abgesagt."
                        : $"Dein Termin am {when} ist abgesagt.",
                    .. model.Reason is null ? Array.Empty<string>() : [$"Grund: {model.Reason}"],
                    model.CreditUsed
                        ? "Da die Absage nach der Stornierungsfrist erfolgte, wird die Einheit verrechnet."
                        : "Die Einheit wurde dir wieder gutgeschrieben, du kannst also einen neuen Termin buchen.",
                ],
                new EmailButton("Meine Termine anzeigen", link)),
        };
    }
}
