using CoachDili.Application.Appointments.Notifications;
using CoachDili.Domain.Common;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class AppointmentBookedEmailTemplate(IOptions<AppOptions> appOptions) : IEmailTemplate<AppointmentBookedEmail>
{
    public EmailContent Render(AppointmentBookedEmail model, Language language)
    {
        var link = appOptions.Value.BuildUrl("/client/appointments");
        var when = AppointmentTimeFormat.Period(model.Start, model.End, model.TimeZone, language);

        return language switch
        {
            Language.En => EmailLayout.Compose(
                language,
                "Your appointment is booked",
                [
                    $"Hello {model.FirstName}",
                    $"Your appointment is booked: {when}.",
                    .. model.Location is null ? Array.Empty<string>() : [$"Location: {model.Location}"],
                    "If you cannot come, please cancel it in the app as early as possible.",
                ],
                new EmailButton("Show my appointments", link)),
            _ => EmailLayout.Compose(
                language,
                "Dein Termin ist gebucht",
                [
                    $"Hallo {model.FirstName}",
                    $"Dein Termin ist gebucht: {when}.",
                    .. model.Location is null ? Array.Empty<string>() : [$"Ort: {model.Location}"],
                    "Falls du nicht kommen kannst, sage ihn bitte so früh wie möglich in der App ab.",
                ],
                new EmailButton("Meine Termine anzeigen", link)),
        };
    }
}
