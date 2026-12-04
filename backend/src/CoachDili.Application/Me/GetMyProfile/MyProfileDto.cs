namespace CoachDili.Application.Me.GetMyProfile;

/// <summary>What a client sees of their own master data (never the trainer notes).</summary>
/// <param name="PreferredLanguage"><c>de</c> or <c>en</c>.</param>
public sealed record MyProfileDto(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string PreferredLanguage);
