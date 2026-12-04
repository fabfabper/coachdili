using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Auth;

public static class AuthErrors
{
    // Deliberately generic: must not reveal whether the email exists.
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Auth.InvalidCredentials", "The email address or password is incorrect.");

    public static readonly Error LockedOut =
        Error.Locked("Auth.LockedOut", "The account is temporarily locked because of too many failed sign-in attempts.");

    public static readonly Error NotAuthenticated =
        Error.Unauthorized("Auth.NotAuthenticated", "You are not signed in.");

    public const string PasswordRequiredCode = "Auth.PasswordRequired";
    public const string NewPasswordRequiredCode = "Auth.NewPasswordRequired";
    public const string TokenRequiredCode = "Auth.TokenRequired";

    // Validation codes returned by IIdentityService (as ValidationError entries).
    public const string InvalidTokenCode = "Auth.InvalidToken";
    public const string PasswordTooShortCode = "Auth.PasswordTooShort";
    public const string PasswordInvalidCode = "Auth.PasswordInvalid";
    public const string CurrentPasswordIncorrectCode = "Auth.CurrentPasswordIncorrect";

    /// <summary>Invalid, expired or already used token (reported on the <c>token</c> field).</summary>
    public static ValidationError InvalidToken() =>
        new(new Dictionary<string, string[]> { ["token"] = [InvalidTokenCode] });
}
