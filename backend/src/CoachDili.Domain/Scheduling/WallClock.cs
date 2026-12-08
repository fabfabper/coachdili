namespace CoachDili.Domain.Scheduling;

internal static class WallClock
{
    /// <summary>The instant of a wall-clock time in <paramref name="timeZone"/>; a time skipped by DST is moved forward by the gap.</summary>
    public static DateTimeOffset ToInstant(DateOnly date, TimeOnly time, TimeZoneInfo timeZone)
    {
        var local = date.ToDateTime(time);
        var offset = timeZone.IsInvalidTime(local)
            ? timeZone.GetUtcOffset(local.AddHours(-3))
            : timeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
