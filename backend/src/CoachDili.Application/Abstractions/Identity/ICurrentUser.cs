namespace CoachDili.Application.Abstractions.Identity;

/// <summary>The authenticated user of the current request (roles and client scope follow in M1-1).</summary>
public interface ICurrentUser
{
    /// <summary>Null when there is no authenticated user (anonymous request or background job).</summary>
    Guid? UserId { get; }
}
