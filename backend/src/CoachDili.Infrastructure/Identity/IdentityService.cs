using System.Text;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Auth;
using CoachDili.Domain.Abstractions;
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
            return InvalidToken();
        }

        var result = await userManager.ResetPasswordAsync(user, decodedToken, newPassword);
        if (!result.Succeeded)
        {
            return ToValidationError(result, newPasswordField: "newPassword");
        }

        // Proving access to the mailbox is enough to end a lockout caused by someone guessing passwords.
        await userManager.SetLockoutEndDateAsync(user, lockoutEnd: null);
        await userManager.ResetAccessFailedCountAsync(user);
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

    private static ValidationError InvalidToken() =>
        new(new Dictionary<string, string[]> { ["token"] = [AuthErrors.InvalidTokenCode] });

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
