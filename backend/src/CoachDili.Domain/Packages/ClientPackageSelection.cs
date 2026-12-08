namespace CoachDili.Domain.Packages;

/// <summary>Default choice of the ClientPackage whose credit pays for a booking (docs/domain.md §4.3).</summary>
public static class ClientPackageSelection
{
    /// <summary>
    /// The soonest-expiring usable package: packages with an expiry date first (by <c>ValidUntil</c>), then packages
    /// without expiry (oldest <c>SoldAt</c> first). Null if none can cover the appointment.
    /// </summary>
    /// <param name="startDate">The appointment's start date in the practice time zone.</param>
    public static ClientPackage? SelectFor(IEnumerable<ClientPackage> packages, DateOnly startDate, int durationMinutes) =>
        packages
            .Where(p => p.CanCover(startDate, durationMinutes).IsSuccess)
            .OrderBy(p => p.ValidUntil is null)
            .ThenBy(p => p.ValidUntil)
            .ThenBy(p => p.SoldAt)
            .ThenBy(p => p.Id.Value)
            .FirstOrDefault();
}
