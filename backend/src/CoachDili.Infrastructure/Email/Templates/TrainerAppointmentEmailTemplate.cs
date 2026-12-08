using CoachDili.Application.Appointments.Notifications;
using CoachDili.Domain.Common;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class TrainerAppointmentEmailTemplate(IOptions<AppOptions> appOptions) : IEmailTemplate<TrainerAppointmentEmail>
{
    public EmailContent Render(TrainerAppointmentEmail model, Language language)
    {
        var link = appOptions.Value.BuildUrl("/trainer");
        var when = AppointmentTimeFormat.Period(model.Start, model.End, model.TimeZone, language);
        var name = model.ClientName;

        var (subject, text) = (model.Notice, language) switch
        {
            (TrainerAppointmentNotice.BookedByClient, Language.En) =>
                ($"New booking: {name}", $"{name} has booked an appointment: {when}."),
            (TrainerAppointmentNotice.CancelledByClient, Language.En) =>
                ($"Cancellation: {name}", $"{name} has cancelled the appointment on {when}. The session was credited back."),
            (TrainerAppointmentNotice.LateCancelledByClient, Language.En) =>
                ($"Late cancellation: {name}", $"{name} has cancelled the appointment on {when} after the cancellation deadline. The session is used."),
            (TrainerAppointmentNotice.LatePaymentSlotUnavailable, Language.En) =>
                ($"Late payment: {name}", $"{name} paid for the appointment on {when} only after the reservation had ended, and the time was taken. The paid session was credited to {name}, who has been asked to rebook."),
            (TrainerAppointmentNotice.BookedByClient, _) =>
                ($"Neue Buchung: {name}", $"{name} hat einen Termin gebucht: {when}."),
            (TrainerAppointmentNotice.CancelledByClient, _) =>
                ($"Absage: {name}", $"{name} hat den Termin am {when} abgesagt. Die Einheit wurde gutgeschrieben."),
            (TrainerAppointmentNotice.LateCancelledByClient, _) =>
                ($"Kurzfristige Absage: {name}", $"{name} hat den Termin am {when} nach der Stornierungsfrist abgesagt. Die Einheit wird verrechnet."),
            _ =>
                ($"Verspätete Zahlung: {name}", $"{name} hat den Termin am {when} erst nach Ablauf der Reservation bezahlt, und der Termin war bereits vergeben. Die bezahlte Einheit wurde gutgeschrieben; {name} wurde gebeten, neu zu buchen."),
        };

        return EmailLayout.Compose(
            language,
            subject,
            [text],
            new EmailButton(language == Language.En ? "Open CoachDili" : "CoachDili öffnen", link));
    }
}
