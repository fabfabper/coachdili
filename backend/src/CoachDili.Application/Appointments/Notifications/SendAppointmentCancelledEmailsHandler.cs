using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Appointments.Events;

namespace CoachDili.Application.Appointments.Notifications;

/// <summary>Cancellation notice to the client; the trainer is told when the client cancelled (if enabled).</summary>
internal sealed class SendAppointmentCancelledEmailsHandler(
    IAppDbContext db,
    IEmailSender emailSender,
    ISettingsProvider settingsProvider,
    TimeProvider clock)
    : IDomainEventHandler<AppointmentCancelled>
{
    public async Task Handle(AppointmentCancelled domainEvent, CancellationToken cancellationToken)
    {
        if (await db.FindNotifiableAsync(domainEvent.AppointmentId, clock.GetUtcNow(), cancellationToken) is not { } notifiable)
        {
            return;
        }

        var (appointment, client) = notifiable;

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var byTrainer = appointment.CancelledBy == AppointmentParty.Trainer;
        var late = appointment.Status == AppointmentStatus.LateCancelled;
        emailSender.Enqueue(
            client.Email,
            client.PreferredLanguage,
            new AppointmentCancelledEmail(
                client.FirstName,
                appointment.Start,
                appointment.End,
                settings.Practice.TimeZone,
                byTrainer,
                late,
                byTrainer ? appointment.CancellationReason : null));

        if (!byTrainer && settings.Notifications.NotifyTrainerOnClientBooking)
        {
            var notice = late ? TrainerAppointmentNotice.LateCancelledByClient : TrainerAppointmentNotice.CancelledByClient;
            emailSender.EnqueueForTrainer(settings, notice, client, appointment);
        }
    }
}
