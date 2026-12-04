using CoachDili.Application.Abstractions.Settings;

namespace CoachDili.Application.Settings.GetPracticeSettings;

/// <param name="Version">Send back unchanged with the update (optimistic concurrency).</param>
/// <param name="CurrencyLocked">The currency can no longer be changed (products, orders or payments exist).</param>
public sealed record PracticeSettingsDetailsDto(
    uint Version,
    bool CurrencyLocked,
    PracticeInfoDto Practice,
    SchedulingSettingsDto Scheduling,
    PaymentSettingsDto Payments,
    NotificationSettingsDto Notifications);
