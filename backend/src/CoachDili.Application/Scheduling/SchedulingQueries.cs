namespace CoachDili.Application.Scheduling;

internal static class SchedulingQueries
{
    /// <summary>The availability row is created on startup; its absence is a deployment error, not a user error.</summary>
    public static InvalidOperationException AvailabilityMissing() =>
        new("The weekly availability row is missing. It is created on startup by the settings seeder.");
}
