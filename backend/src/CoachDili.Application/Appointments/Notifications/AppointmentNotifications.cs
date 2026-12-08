using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.Notifications;

internal static class AppointmentNotifications
{
    /// <summary>
    /// The appointment and its client, or null if nobody should be notified: archived clients (archiving cancels their
    /// appointments) and appointments that have already started (bookkeeping by the trainer).
    /// </summary>
    public static async Task<(Appointment Appointment, Client Client)?> FindNotifiableAsync(
        this IAppDbContext db,
        AppointmentId id,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var appointment = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == id, cancellationToken);
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == appointment.ClientId, cancellationToken);
        return client.IsArchived || appointment.Start <= now ? null : (appointment, client);
    }

    /// <summary>Emails the trainer at <c>Practice.ContactEmail</c> (skipped if empty) in the practice's default language.</summary>
    public static void EnqueueForTrainer(
        this IEmailSender emailSender,
        PracticeSettingsDto settings,
        TrainerAppointmentNotice notice,
        Client client,
        Appointment appointment)
    {
        if (string.IsNullOrWhiteSpace(settings.Practice.ContactEmail))
        {
            return;
        }

        emailSender.Enqueue(
            settings.Practice.ContactEmail,
            settings.DefaultLanguage,
            new TrainerAppointmentEmail(
                notice,
                $"{client.FirstName} {client.LastName}",
                appointment.Start,
                appointment.End,
                settings.Practice.TimeZone));
    }
}
