using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Settings.GetPracticeSettings;

public sealed record GetPracticeSettingsQuery : IQuery<PracticeSettingsDetailsDto>;
