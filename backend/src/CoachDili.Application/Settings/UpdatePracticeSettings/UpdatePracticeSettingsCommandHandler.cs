using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Settings.UpdatePracticeSettings;

internal sealed class UpdatePracticeSettingsCommandHandler(IAppDbContext db, ICurrencyUsage currencyUsage)
    : ICommandHandler<UpdatePracticeSettingsCommand>
{
    public async Task<Result> Handle(UpdatePracticeSettingsCommand command, CancellationToken cancellationToken)
    {
        var settings = await db.PracticeSettings.SingleOrDefaultAsync(cancellationToken)
            ?? throw PracticeSettingsQueries.Missing();

        // A concurrent save after this check is caught by the xmin concurrency token (→ 409 as well).
        if (settings.Version != command.Version)
        {
            return CommonErrors.ConcurrencyConflict;
        }

        var (p, s, pay, n) = (command.Practice, command.Scheduling, command.Payments, command.Notifications);
        var practice = PracticeInfo.Create(p.Name, p.ContactEmail, p.TimeZone, p.Currency, p.DefaultLanguage);
        var scheduling = SchedulingSettings.Create(
            s.CancellationDeadlineHours,
            s.MinBookingLeadTimeHours,
            s.MaxBookingHorizonDays,
            s.BufferMinutes,
            s.SlotGranularityMinutes,
            s.MaxOpenBookingsPerClient,
            s.ClientSelfBookingEnabled);
        var payments = PaymentSettings.Create(pay.OnlinePaymentsEnabled, pay.CheckoutTimeoutMinutes);
        var notifications = NotificationSettings.Create(n.NotifyTrainerOnClientBooking, n.ReminderHoursBefore);

        var errors = new FieldErrors().Merge(practice).Merge(scheduling).Merge(payments).Merge(notifications);
        if (errors.HasErrors)
        {
            return errors.ToError();
        }

        var currencyInUse = await currencyUsage.IsInUseAsync(cancellationToken);
        return settings.Update(practice.Value, scheduling.Value, payments.Value, notifications.Value, currencyInUse);
    }
}
