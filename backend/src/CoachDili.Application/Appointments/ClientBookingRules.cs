using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Scheduling;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments;

internal static class ClientBookingRules
{
    /// <summary>
    /// Checks a client booking of <paramref name="durationMinutes"/> at <paramref name="start"/> against
    /// docs/domain.md §5, rules 2–4 and 6 (rule 1 is the caller's, rule 5 the package's or product's). The start must be
    /// one of the offered slots. Ends stale payment holds of the slot (see <see cref="AppointmentSlotChecks"/>).
    /// </summary>
    /// <param name="releasedHolds">Holds of the client ended in this unit of work (not saved yet), not counted as open.</param>
    public static async Task<Result> CheckClientBookingAsync(
        this IAppDbContext db,
        PracticeSettingsDto settings,
        ClientId clientId,
        DateTimeOffset start,
        int durationMinutes,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        IReadOnlyCollection<AppointmentId>? releasedHolds = null)
    {
        var scheduling = settings.Scheduling;
        if (!scheduling.ClientSelfBookingEnabled)
        {
            return AppointmentErrors.SelfBookingDisabled;
        }

        if (start <= now)
        {
            return AppointmentErrors.InPast;
        }

        if (start < now.AddHours(scheduling.MinBookingLeadTimeHours))
        {
            return AppointmentErrors.TooShortNotice;
        }

        if (start > now.AddDays(scheduling.MaxBookingHorizonDays))
        {
            return AppointmentErrors.TooFarAhead;
        }

        var end = start.AddMinutes(durationMinutes);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Practice.TimeZone);
        var availability = await db.WeeklyAvailability.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw SchedulingQueries.AvailabilityMissing();
        var timeOffs = await db.TimeOffs.AsNoTracking().Where(t => t.Start < end && t.End > start).ToListAsync(cancellationToken);
        var available = AvailabilityCheck.Check(start, end, timeZone, availability.Rules, timeOffs);
        if (available.IsFailure)
        {
            return available;
        }

        var date = settings.Today(start);
        var grid = SlotCalculator.Calculate(
            new SlotRequest(date, date, durationMinutes, scheduling.SlotGranularityMinutes, TimeSpan.Zero, EarliestStart: DateTimeOffset.MinValue),
            timeZone,
            availability.Rules,
            [],
            [],
            now);
        if (!grid.Any(slot => slot.Start == start))
        {
            return AppointmentErrors.NotASlot;
        }

        var released = releasedHolds ?? [];
        var openBookings = await db.Appointments.CountAsync(
            a => a.ClientId == clientId
                && !released.Contains(a.Id)
                && a.Start > now
                && (a.Status == AppointmentStatus.Scheduled
                    || (a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt > now)),
            cancellationToken);
        if (openBookings >= scheduling.MaxOpenBookingsPerClient)
        {
            return AppointmentErrors.TooManyOpenBookings;
        }

        return await db.CheckSlotAsync(start, end, TimeSpan.FromMinutes(scheduling.BufferMinutes), now, ignore: null, cancellationToken);
    }
}
