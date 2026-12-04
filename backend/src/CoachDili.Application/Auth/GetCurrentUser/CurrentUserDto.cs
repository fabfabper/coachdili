namespace CoachDili.Application.Auth.GetCurrentUser;

/// <param name="Language">The user's preferred UI language (<c>de</c>/<c>en</c>); null when none is stored.</param>
public sealed record CurrentUserDto(
    Guid UserId,
    string Email,
    IReadOnlyList<string> Roles,
    Guid? ClientId,
    string DisplayName,
    string? Language);
