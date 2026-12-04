namespace CoachDili.Application.Abstractions.Identity;

/// <summary>Cookie sign-in for the current request.</summary>
public interface ISignInService
{
    /// <summary>Checks the password (counting failures towards lockout) and issues the auth cookie on success.</summary>
    Task<SignInOutcome> PasswordSignInAsync(string email, string password, bool rememberMe, CancellationToken cancellationToken);

    Task SignOutAsync();
}

public enum SignInOutcome
{
    Succeeded,

    /// <summary>Unknown email, wrong password, or the account may not sign in (e.g. invitation not accepted yet).</summary>
    Failed,

    LockedOut,
}
