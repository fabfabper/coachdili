using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Scheduling;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments;

internal static class AppointmentRules
{
    /// <summary>
    /// Checks a trainer booking of <c>[start, end)</c> (docs/domain.md §5, rule 2). A real overlap always fails. With
    /// <paramref name="allowRuleOverride"/> the trainer may ignore the buffer, the availability and time off.
    /// </summary>
    public static async Task<Result> CheckTrainerBookingAsync(
        this IAppDbContext db,
        PracticeSettingsDto settings,
        DateTimeOffset start,
        DateTimeOffset end,
        DateTimeOffset now,
        AppointmentId? ignore,
        bool allowRuleOverride,
        CancellationToken cancellationToken)
    {
        var slot = await db.CheckSlotAsync(start, end, TimeSpan.FromMinutes(settings.Scheduling.BufferMinutes), now, ignore, cancellationToken);
        if (slot.IsFailure && (slot.Error == AppointmentErrors.Overlap || !allowRuleOverride))
        {
            return slot;
        }

        if (allowRuleOverride)
        {
            return Result.Success();
        }

        var availability = await db.WeeklyAvailability.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw SchedulingQueries.AvailabilityMissing();
        var timeOffs = await db.TimeOffs.AsNoTracking().Where(t => t.Start < end && t.End > start).ToListAsync(cancellationToken);
        return AvailabilityCheck.Check(
            start,
            end,
            TimeZoneInfo.FindSystemTimeZoneById(settings.Practice.TimeZone),
            availability.Rules,
            timeOffs);
    }

    /// <summary>Loads a tracked appointment for a trainer action and checks its <paramref name="version"/>.</summary>
    public static async Task<Result<Appointment>> FindForUpdateAsync(
        this IAppDbContext db,
        Guid rawId,
        uint version,
        CancellationToken cancellationToken)
    {
        var id = AppointmentId.From(rawId);
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (appointment is null)
        {
            return AppointmentErrors.NotFound(rawId);
        }

        // A concurrent change after this check is caught by the xmin concurrency token (→ 409 as well).
        return appointment.Version == version ? appointment : CommonErrors.ConcurrencyConflict;
    }

    /// <summary>The (tracked) package whose credit covers the appointment, if any.</summary>
    public static async Task<Domain.Packages.ClientPackage?> FindPackageAsync(
        this IAppDbContext db,
        Appointment appointment,
        CancellationToken cancellationToken) =>
        appointment.ClientPackageId is { } packageId
            ? await db.ClientPackages.SingleAsync(p => p.Id == packageId, cancellationToken)
            : null;
}
