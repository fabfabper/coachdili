using System.Security.Claims;
using CoachDili.Application.Abstractions.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace CoachDili.Infrastructure.Identity;

internal sealed class SignInService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor httpContextAccessor) : ISignInService
{
    private static string? _dummyPasswordHash;

    public async Task<SignInOutcome> PasswordSignInAsync(
        string email,
        string password,
        bool rememberMe,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            VerifyAgainstDummyHash(password);
            return SignInOutcome.Failed;
        }

        var result = await signInManager.PasswordSignInAsync(user, password, rememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            // A blocked login (archived client) is not a temporary lockout; do not reveal it.
            return IdentityService.IsBlocked(user) ? SignInOutcome.Failed : SignInOutcome.LockedOut;
        }

        if (result.IsNotAllowed)
        {
            // Identity rejects unconfirmed accounts before checking the password.
            VerifyAgainstDummyHash(password);
            return SignInOutcome.Failed;
        }

        if (!result.Succeeded)
        {
            return SignInOutcome.Failed;
        }

        // The cookie only applies to the next request. Switch this request to the new identity too, so
        // anything issued in the same response (the antiforgery token) is bound to the signed-in user.
        SetCurrentPrincipal(await signInManager.CreateUserPrincipalAsync(user));
        return SignInOutcome.Succeeded;
    }

    public async Task SignInAsync(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException($"User '{userId}' does not exist.");
        await signInManager.SignInAsync(user, isPersistent: false);
        SetCurrentPrincipal(await signInManager.CreateUserPrincipalAsync(user));
    }

    public async Task SignOutAsync()
    {
        await signInManager.SignOutAsync();
        SetCurrentPrincipal(new ClaimsPrincipal(new ClaimsIdentity()));
    }

    /// <summary>
    /// Spends the same hashing work as a real password check, so response times do not reveal
    /// whether an email belongs to a (confirmed) account.
    /// </summary>
    private void VerifyAgainstDummyHash(string password)
    {
        var hasher = userManager.PasswordHasher;
        var dummy = new ApplicationUser();
        _dummyPasswordHash ??= hasher.HashPassword(dummy, Guid.NewGuid().ToString());
        hasher.VerifyHashedPassword(dummy, _dummyPasswordHash, password);
    }

    public async Task RefreshSignInAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.GetUserAsync(httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal())
            ?? throw new InvalidOperationException("Refreshing the sign-in requires a signed-in user.");
        await signInManager.RefreshSignInAsync(user);
    }

    private void SetCurrentPrincipal(ClaimsPrincipal principal)
    {
        var httpContext = httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException("Signing in requires an HTTP request.");
        httpContext.User = principal;
    }
}
