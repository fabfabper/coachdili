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
}

public sealed record UserAccount(Guid UserId, string Email, IReadOnlyList<string> Roles);

public sealed record PasswordResetToken(string Email, string Token);
