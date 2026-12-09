namespace CoachDili.Application.Settings.GetPublicSettings;

/// <summary>Non-sensitive settings every visitor may see (e.g. to show or hide the shop, or for help texts).</summary>
/// <param name="CancellationDeadlineHours">Free cancellation up to this many hours before the start.</param>
/// <param name="CheckoutTimeoutMinutes">How long book &amp; pay holds the slot while the client pays.</param>
public sealed record PublicSettingsDto(
    string PracticeName,
    string DefaultLanguage,
    string TimeZone,
    string Currency,
    bool OnlinePaymentsEnabled,
    bool ClientSelfBookingEnabled,
    int CancellationDeadlineHours,
    int CheckoutTimeoutMinutes);
