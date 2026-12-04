using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;

namespace CoachDili.Application.Settings.UpdatePracticeSettings;

/// <summary>Full replacement of all settings. Read them again afterwards for the new version.</summary>
public sealed record UpdatePracticeSettingsCommand(
    uint Version,
    PracticeInfoDto Practice,
    SchedulingSettingsDto Scheduling,
    PaymentSettingsDto Payments,
    NotificationSettingsDto Notifications) : ICommand;
