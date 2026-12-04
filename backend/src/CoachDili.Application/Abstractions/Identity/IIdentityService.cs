namespace CoachDili.Application.Abstractions.Identity;

/// <summary>User accounts (ASP.NET Core Identity) as seen by the Application layer.</summary>
public interface IIdentityService
{
    Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed record UserAccount(Guid UserId, string Email, IReadOnlyList<string> Roles);
