namespace CoachDili.Application.Settings.GetPublicSettings;

/// <summary>Non-sensitive settings every visitor may see (e.g. to show or hide the shop).</summary>
public sealed record PublicSettingsDto(
    string PracticeName,
    string DefaultLanguage,
    string TimeZone,
    string Currency,
    bool OnlinePaymentsEnabled,
    bool ClientSelfBookingEnabled);
