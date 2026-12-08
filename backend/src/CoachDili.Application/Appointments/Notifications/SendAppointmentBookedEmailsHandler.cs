using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Appointments.Events;

namespace CoachDili.Application.Appointments.Notifications;

/// <summary>Booking confirmation to the client; the trainer is told when the client booked (if enabled).</summary>
internal sealed class SendAppointmentBookedEmailsHandler(
    IAppDbContext db,
    IEmailSender emailSender,
    ISettingsProvider settingsProvider,
    TimeProvider clock)
    : IDomainEventHandler<AppointmentBooked>
{
    public async Task Handle(AppointmentBooked domainEvent, CancellationToken cancellationToken)
    {
        if (await db.FindNotifiableAsync(domainEvent.AppointmentId, clock.GetUtcNow(), cancellationToken) is not { } notifiable)
        {
            return;
        }

        var (appointment, client) = notifiable;

        var settings = await settingsProvider.GetAsync(cancellationToken);
        emailSender.Enqueue(
            client.Email,
            client.PreferredLanguage,
            new AppointmentBookedEmail(client.FirstName, appointment.Start, appointment.End, settings.Practice.TimeZone, appointment.Location));

        if (appointment.BookedBy == AppointmentParty.Client && settings.Notifications.NotifyTrainerOnClientBooking)
        {
            emailSender.EnqueueForTrainer(settings, TrainerAppointmentNotice.BookedByClient, client, appointment);
        }
    }
}
