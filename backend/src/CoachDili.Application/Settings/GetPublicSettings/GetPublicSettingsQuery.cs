using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Settings.GetPublicSettings;

public sealed record GetPublicSettingsQuery : IQuery<PublicSettingsDto>;
