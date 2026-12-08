using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Appointments;

/// <summary>
/// The no-overlap rule (docs/domain.md §4.6): blocking appointments (scheduled, or holds that have not expired) must
/// not overlap, and must keep <c>Scheduling.BufferMinutes</c> between them.
/// </summary>
public static class AppointmentConflicts
{
    /// <summary>
    /// <see cref="AppointmentErrors.Overlap"/> if the period <c>[start, end)</c> intersects a blocking appointment,
    /// <see cref="AppointmentErrors.BufferConflict"/> if it only comes closer than <paramref name="buffer"/>, else success.
    /// </summary>
    /// <param name="others">Candidates (e.g. all appointments near the period); <paramref name="ignore"/> is skipped.</param>
    public static Result Check(
        IEnumerable<Appointment> others,
        DateTimeOffset start,
        DateTimeOffset end,
        TimeSpan buffer,
        DateTimeOffset now,
        AppointmentId? ignore = null)
    {
        var blocking = others.Where(a => a.Id != ignore && a.IsBlocking(now)).ToList();
        if (blocking.Any(a => a.Start < end && start < a.End))
        {
            return AppointmentErrors.Overlap;
        }

        return blocking.Any(a => a.Start < end + buffer && start < a.End + buffer)
            ? AppointmentErrors.BufferConflict
            : Result.Success();
    }
}
