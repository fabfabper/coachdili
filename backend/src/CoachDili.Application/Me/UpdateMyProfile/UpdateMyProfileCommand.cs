using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Me.UpdateMyProfile;

/// <summary>Self-service change of the signed-in client's contact preferences.</summary>
/// <param name="PreferredLanguage"><c>de</c> or <c>en</c>.</param>
public sealed record UpdateMyProfileCommand(string? Phone, string PreferredLanguage) : ICommand;
