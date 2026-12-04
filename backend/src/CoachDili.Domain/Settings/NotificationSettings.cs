using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Settings;

public sealed record NotificationSettings
{
    private NotificationSettings(bool notifyTrainerOnClientBooking, int? reminderHoursBefore)
    {
        NotifyTrainerOnClientBooking = notifyTrainerOnClientBooking;
        ReminderHoursBefore = reminderHoursBefore;
    }

    public bool NotifyTrainerOnClientBooking { get; }

    /// <summary>Appointment reminder lead time; null = no reminders. Reminders are not sent yet (later milestone).</summary>
    public int? ReminderHoursBefore { get; }

    public static NotificationSettings Default { get; } = new(true, null);

    public static Result<NotificationSettings> Create(bool notifyTrainerOnClientBooking, int? reminderHoursBefore)
    {
        var errors = new FieldErrors("notifications")
            .Require(reminderHoursBefore is null or (>= 1 and <= 72), "reminderHoursBefore", SettingsErrors.OutOfRange);

        return errors.HasErrors ? errors.ToError() : new NotificationSettings(notifyTrainerOnClientBooking, reminderHoursBefore);
    }
}
