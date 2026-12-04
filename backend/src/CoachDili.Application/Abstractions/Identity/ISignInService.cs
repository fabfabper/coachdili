namespace CoachDili.Application.Abstractions.Identity;

/// <summary>Cookie sign-in for the current request.</summary>
public interface ISignInService
{
    /// <summary>Checks the password (counting failures towards lockout) and issues the auth cookie on success.</summary>
    Task<SignInOutcome> PasswordSignInAsync(string email, string password, bool rememberMe, CancellationToken cancellationToken);

    /// <summary>Issues the auth cookie (session only) without a password check, e.g. right after accepting an invitation.</summary>
    Task SignInAsync(Guid userId, CancellationToken cancellationToken);

    Task SignOutAsync();

    /// <summary>Re-issues the cookie of the signed-in user, e.g. after a password change updated the security stamp.</summary>
    Task RefreshSignInAsync(CancellationToken cancellationToken);
}

public enum SignInOutcome
{
    Succeeded,

    /// <summary>Unknown email, wrong password, or the account may not sign in (e.g. invitation not accepted yet).</summary>
    Failed,

    LockedOut,
}
