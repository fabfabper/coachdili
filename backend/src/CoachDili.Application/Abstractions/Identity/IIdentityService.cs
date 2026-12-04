using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Abstractions.Identity;

/// <summary>User accounts (ASP.NET Core Identity) as seen by the Application layer.</summary>
public interface IIdentityService
{
    Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// A URL-safe reset token for the confirmed account with this email; null when there is no such account
    /// (unknown email, or an invitation that has not been accepted yet).
    /// </summary>
    Task<PasswordResetToken?> GeneratePasswordResetTokenAsync(string email, CancellationToken cancellationToken);

    /// <summary>Sets a new password, invalidates other sessions and lifts a lockout. Fails with validation errors.</summary>
    Task<Result> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken);

    /// <summary>Changes the password after checking the current one. Fails with validation errors.</summary>
    Task<Result> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken);

    /// <summary>
    /// Creates the login of a client (role <c>Client</c>, unconfirmed, no password) or refreshes the pending one
    /// (<paramref name="userId"/>), and returns a URL-safe invitation token. Older invitation tokens become invalid.
    /// Fails when the email belongs to another account or the invitation was already accepted.
    /// </summary>
    Task<Result<InvitationToken>> CreateInvitationAsync(Guid? userId, string email, Guid clientId, CancellationToken cancellationToken);

    /// <summary>Checks the invitation token, sets the first password and confirms the email. Fails with validation errors.</summary>
    Task<Result> AcceptInvitationAsync(Guid userId, string token, string password, CancellationToken cancellationToken);

    /// <summary>Changes the login email (and user name) of an existing user; keeps the confirmation state.</summary>
    Task<Result> ChangeEmailAsync(Guid userId, string email, CancellationToken cancellationToken);

    /// <summary>
    /// Blocks the login permanently (archived client) and signs out existing sessions, or lifts such a block.
    /// A password reset does not lift it.
    /// </summary>
    Task SetLoginBlockedAsync(Guid userId, bool blocked, CancellationToken cancellationToken);
}

public sealed record UserAccount(Guid UserId, string Email, IReadOnlyList<string> Roles);

public sealed record PasswordResetToken(string Email, string Token);

public sealed record InvitationToken(Guid UserId, string Token);
