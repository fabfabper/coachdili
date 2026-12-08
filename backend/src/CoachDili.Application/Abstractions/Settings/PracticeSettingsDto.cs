using CoachDili.Domain.Common;
using CoachDili.Domain.Settings;

namespace CoachDili.Application.Abstractions.Settings;

/// <summary>Immutable snapshot of the practice settings (docs/settings.md §3). Languages as <c>de</c>/<c>en</c>.</summary>
public sealed record PracticeSettingsDto(
    PracticeInfoDto Practice,
    SchedulingSettingsDto Scheduling,
    PaymentSettingsDto Payments,
    NotificationSettingsDto Notifications)
{
    public static PracticeSettingsDto From(PracticeSettings settings) => new(
        new PracticeInfoDto(
            settings.Practice.Name,
            settings.Practice.ContactEmail,
            settings.Practice.TimeZone,
            settings.Practice.Currency,
            settings.Practice.DefaultLanguage.ToCode()),
        new SchedulingSettingsDto(
            settings.Scheduling.CancellationDeadlineHours,
            settings.Scheduling.MinBookingLeadTimeHours,
            settings.Scheduling.MaxBookingHorizonDays,
            settings.Scheduling.BufferMinutes,
            settings.Scheduling.SlotGranularityMinutes,
            settings.Scheduling.MaxOpenBookingsPerClient,
            settings.Scheduling.ClientSelfBookingEnabled),
        new PaymentSettingsDto(settings.Payments.OnlinePaymentsEnabled, settings.Payments.CheckoutTimeoutMinutes),
        new NotificationSettingsDto(
            settings.Notifications.NotifyTrainerOnClientBooking,
            settings.Notifications.ReminderHoursBefore));

    /// <summary>The default language as enum (always valid: it was validated when saved).</summary>
    public Language DefaultLanguage => LanguageCodes.FromCode(Practice.DefaultLanguage) ?? Language.De;

    /// <summary>The calendar date of <paramref name="now"/> in the practice time zone.</summary>
    public DateOnly Today(DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(Practice.TimeZone)).DateTime);

    /// <summary>The instant (in UTC) at which <paramref name="date"/> starts (local midnight) in the practice time zone.</summary>
    public DateTimeOffset StartOfDay(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, TimeZoneInfo.FindSystemTimeZoneById(Practice.TimeZone).GetUtcOffset(local)).ToUniversalTime();
    }
}

public sealed record PracticeInfoDto(string Name, string? ContactEmail, string TimeZone, string Currency, string DefaultLanguage);

public sealed record SchedulingSettingsDto(
    int CancellationDeadlineHours,
    int MinBookingLeadTimeHours,
    int MaxBookingHorizonDays,
    int BufferMinutes,
    int SlotGranularityMinutes,
    int MaxOpenBookingsPerClient,
    bool ClientSelfBookingEnabled);

public sealed record PaymentSettingsDto(bool OnlinePaymentsEnabled, int CheckoutTimeoutMinutes);

public sealed record NotificationSettingsDto(bool NotifyTrainerOnClientBooking, int? ReminderHoursBefore);
