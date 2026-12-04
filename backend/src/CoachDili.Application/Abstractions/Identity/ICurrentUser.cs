namespace CoachDili.Application.Abstractions.Identity;

/// <summary>The authenticated user of the current request.</summary>
public interface ICurrentUser
{
    /// <summary>Null when there is no authenticated user (anonymous request or background job).</summary>
    Guid? UserId { get; }

    bool IsTrainer { get; }

    /// <summary>The domain client of the signed-in user; null for the trainer, anonymous requests and background jobs.</summary>
    Guid? ClientId { get; }
}
