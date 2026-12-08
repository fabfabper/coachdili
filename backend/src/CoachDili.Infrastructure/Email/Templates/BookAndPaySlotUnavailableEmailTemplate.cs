using CoachDili.Application.Appointments.Notifications;
using CoachDili.Domain.Common;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class BookAndPaySlotUnavailableEmailTemplate(IOptions<AppOptions> appOptions) : IEmailTemplate<BookAndPaySlotUnavailableEmail>
{
    public EmailContent Render(BookAndPaySlotUnavailableEmail model, Language language)
    {
        var link = appOptions.Value.BuildUrl("/client/packages");
        var when = AppointmentTimeFormat.Start(model.Start, model.TimeZone, language);

        return language switch
        {
            Language.En => EmailLayout.Compose(
                language,
                "Your payment arrived – please choose a new time",
                [
                    $"Hello {model.FirstName}",
                    $"We have received your payment, but only after the reservation for {when} had ended, and the time has been booked in the meantime.",
                    "The paid session has been credited to you. Please use it to book a new appointment.",
                ],
                new EmailButton("Show my packages", link)),
            _ => EmailLayout.Compose(
                language,
                "Deine Zahlung ist eingegangen – bitte wähle einen neuen Termin",
                [
                    $"Hallo {model.FirstName}",
                    $"Wir haben deine Zahlung erhalten, aber erst nachdem die Reservation für {when} abgelaufen war, und der Termin ist inzwischen vergeben.",
                    "Die bezahlte Einheit wurde dir gutgeschrieben. Buche damit bitte einen neuen Termin.",
                ],
                new EmailButton("Meine Abos anzeigen", link)),
        };
    }
}
