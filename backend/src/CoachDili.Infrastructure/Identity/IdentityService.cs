using System.Security.Claims;
using System.Text;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Auth;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace CoachDili.Infrastructure.Identity;

internal sealed class IdentityService(UserManager<ApplicationUser> userManager) : IIdentityService
{
    public async Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user);
        return new UserAccount(user.Id, user.Email ?? string.Empty, [.. roles.Order(StringComparer.Ordinal)]);
    }

    public async Task<PasswordResetToken?> GeneratePasswordResetTokenAsync(string email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByEmailAsync(email);
        if (user is not { EmailConfirmed: true, Email: { } userEmail })
        {
            return null;
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        return new PasswordResetToken(userEmail, Encode(token));
    }

    public async Task<Result> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || Decode(token) is not { } decodedToken)
        {
            return AuthErrors.InvalidToken();
        }

        var result = await userManager.ResetPasswordAsync(user, decodedToken, newPassword);
        if (!result.Succeeded)
        {
            return ToValidationError(result, newPasswordField: "newPassword");
        }

        // Proving access to the mailbox is enough to end a lockout caused by someone guessing passwords,
        // but not the block of an archived client.
        if (!IsBlocked(user))
        {
            await userManager.SetLockoutEndDateAsync(user, lockoutEnd: null);
            await userManager.ResetAccessFailedCountAsync(user);
        }

        return Result.Success();
    }

    public async Task<Result> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return AuthErrors.NotAuthenticated;
        }

        var result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        return result.Succeeded ? Result.Success() : ToValidationError(result, newPasswordField: "newPassword");
    }

    public async Task<Result<InvitationToken>> CreateInvitationAsync(
        Guid? userId,
        string email,
        Guid clientId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = userId is { } id ? await userManager.FindByIdAsync(id.ToString()) : null;

        if (user is null)
        {
            if (await userManager.FindByEmailAsync(email) is not null)
            {
                return ClientErrors.EmailUsedByAnotherAccount;
            }

            user = new ApplicationUser { UserName = email, Email = email };
            var created = await userManager.CreateAsync(user);
            if (!created.Succeeded)
            {
                return ToEmailConflictOrThrow(created);
            }

            EnsureSucceeded(await userManager.AddToRoleAsync(user, Roles.Client));
            EnsureSucceeded(await userManager.AddClaimAsync(user, new Claim(CoachDiliClaimTypes.ClientId, clientId.ToString())));
        }
        else
        {
            if (user.EmailConfirmed)
            {
                return ClientErrors.InvitationAlreadyAccepted;
            }

            var changed = await ChangeEmailAsync(user, email);
            if (changed.IsFailure)
            {
                return changed.Error;
            }

            // Invalidates the tokens of earlier invitations.
            EnsureSucceeded(await userManager.UpdateSecurityStampAsync(user));
        }

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        return new InvitationToken(user.Id, Encode(token));
    }

    public async Task<Result> AcceptInvitationAsync(Guid userId, string token, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || user.EmailConfirmed || IsBlocked(user) || Decode(token) is not { } decodedToken)
        {
            return AuthErrors.InvalidToken();
        }

        var tokenValid = await userManager.VerifyUserTokenAsync(
            user,
            userManager.Options.Tokens.EmailConfirmationTokenProvider,
            UserManager<ApplicationUser>.ConfirmEmailTokenPurpose,
            decodedToken);
        if (!tokenValid)
        {
            return AuthErrors.InvalidToken();
        }

        // Saved together with the password; AddPasswordAsync validates the password before saving anything.
        user.EmailConfirmed = true;
        var result = await userManager.AddPasswordAsync(user, password);
        if (!result.Succeeded)
        {
            user.EmailConfirmed = false;
            return ToValidationError(result, newPasswordField: "password");
        }

        return Result.Success();
    }

    public async Task<Result> ChangeEmailAsync(Guid userId, string email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null ? Result.Success() : await ChangeEmailAsync(user, email);
    }

    public async Task SetLoginBlockedAsync(Guid userId, bool blocked, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return;
        }

        if (blocked)
        {
            EnsureSucceeded(await userManager.SetLockoutEnabledAsync(user, enabled: true));
            EnsureSucceeded(await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue));
            // Signs out existing sessions at the next security stamp validation.
            EnsureSucceeded(await userManager.UpdateSecurityStampAsync(user));
        }
        else if (IsBlocked(user))
        {
            EnsureSucceeded(await userManager.SetLockoutEndDateAsync(user, lockoutEnd: null));
            EnsureSucceeded(await userManager.ResetAccessFailedCountAsync(user));
        }
    }

    /// <summary>True when the login was blocked by <see cref="SetLoginBlockedAsync"/> (not a temporary lockout).</summary>
    internal static bool IsBlocked(ApplicationUser user) => user.LockoutEnd == DateTimeOffset.MaxValue;

    private async Task<Result> ChangeEmailAsync(ApplicationUser user, string email)
    {
        if (string.Equals(user.Email, email, StringComparison.Ordinal))
        {
            return Result.Success();
        }

        // Set directly: SetEmailAsync would reset EmailConfirmed and lock an accepted client out.
        user.Email = email;
        user.UserName = email;
        await userManager.UpdateNormalizedEmailAsync(user);
        await userManager.UpdateNormalizedUserNameAsync(user);
        var result = await userManager.UpdateAsync(user);
        return result.Succeeded ? Result.Success() : ToEmailConflictOrThrow(result);
    }

    private static Error ToEmailConflictOrThrow(IdentityResult result) =>
        result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName))
            ? ClientErrors.EmailUsedByAnotherAccount
            : throw new InvalidOperationException($"Identity operation failed: {string.Join(", ", result.Errors.Select(e => e.Code))}");

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Identity operation failed: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        }
    }

    // Identity tokens contain '+', '/' and '='; links carry them Base64Url-encoded.
    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static string? Decode(string token)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static ValidationError ToValidationError(IdentityResult result, string newPasswordField)
    {
        var errors = new Dictionary<string, List<string>>();
        foreach (var error in result.Errors)
        {
            var (field, code) = error.Code switch
            {
                nameof(IdentityErrorDescriber.InvalidToken) => ("token", AuthErrors.InvalidTokenCode),
                nameof(IdentityErrorDescriber.PasswordMismatch) => ("currentPassword", AuthErrors.CurrentPasswordIncorrectCode),
                nameof(IdentityErrorDescriber.PasswordTooShort) => (newPasswordField, AuthErrors.PasswordTooShortCode),
                _ => (newPasswordField, AuthErrors.PasswordInvalidCode),
            };
            if (!errors.TryGetValue(field, out var codes))
            {
                errors[field] = codes = [];
            }

            if (!codes.Contains(code))
            {
                codes.Add(code);
            }
        }

        return new ValidationError(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }
}
