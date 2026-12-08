using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Orders.Events;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.Notifications;

/// <summary>Late payment edge case (docs/domain.md §4.4): client and trainer are told so the client can rebook.</summary>
internal sealed class SendBookAndPaySlotUnavailableEmailsHandler(IAppDbContext db, IEmailSender emailSender, ISettingsProvider settingsProvider)
    : IDomainEventHandler<BookAndPaySlotUnavailable>
{
    public async Task Handle(BookAndPaySlotUnavailable domainEvent, CancellationToken cancellationToken)
    {
        var appointment = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == domainEvent.AppointmentId, cancellationToken);
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == appointment.ClientId, cancellationToken);
        var settings = await settingsProvider.GetAsync(cancellationToken);

        if (!client.IsArchived)
        {
            emailSender.Enqueue(
                client.Email,
                client.PreferredLanguage,
                new BookAndPaySlotUnavailableEmail(client.FirstName, appointment.Start, settings.Practice.TimeZone));
        }

        emailSender.EnqueueForTrainer(settings, TrainerAppointmentNotice.LatePaymentSlotUnavailable, client, appointment);
    }
}
