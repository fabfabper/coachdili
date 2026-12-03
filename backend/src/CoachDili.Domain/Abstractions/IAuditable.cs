namespace CoachDili.Domain.Abstractions;

/// <summary>
/// Audit fields set by Infrastructure on save; implement with private setters.
/// <c>CreatedBy</c>/<c>ModifiedBy</c> are null for changes made by the system (e.g. background jobs).
/// </summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; }

    Guid? CreatedBy { get; }

    DateTimeOffset? ModifiedAt { get; }

    Guid? ModifiedBy { get; }
}
