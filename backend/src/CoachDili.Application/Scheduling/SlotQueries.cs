using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Settings;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Scheduling;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling;

internal static class SlotQueries
{
    /// <summary>Loads availability, time off and appointments around the requested days and computes the slots.</summary>
    public static async Task<IReadOnlyList<SlotDto>> CalculateSlotsAsync(
        this IAppDbContext db,
        PracticeSettingsDto settings,
        SlotRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Practice.TimeZone);
        var from = settings.StartOfDay(request.From) - request.Buffer;
        var to = settings.StartOfDay(request.To.AddDays(1)) + request.Buffer;

        var availability = await db.WeeklyAvailability.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw SchedulingQueries.AvailabilityMissing();
        var timeOffs = await db.TimeOffs.AsNoTracking()
            .Where(t => t.Start < to && t.End > from)
            .ToListAsync(cancellationToken);
        var appointments = await db.Appointments.AsNoTracking()
            .Where(a => (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.PendingPayment)
                && a.Start < to
                && a.End > from)
            .ToListAsync(cancellationToken);

        return [.. SlotCalculator.Calculate(request, timeZone, availability.Rules, timeOffs, appointments, now)
            .Select(s => new SlotDto(s.Start, s.End))];
    }

    /// <summary>Both dates are required, <c>from ≤ to</c>, at most <see cref="SlotErrors.MaxRangeDays"/> days.</summary>
    public static void ValidRange<T>(this AbstractValidator<T> validator, Func<T, DateOnly?> from, Func<T, DateOnly?> to)
    {
        validator.RuleFor(q => from(q)).NotNull().WithErrorCode(SettingsValidationCodes.Required).OverridePropertyName("from");
        validator.RuleFor(q => to(q)).NotNull().WithErrorCode(SettingsValidationCodes.Required).OverridePropertyName("to");
        validator.RuleFor(q => to(q))
            .Must((query, end) => from(query) is not { } start || end is not { } last || start <= last)
            .WithErrorCode(SlotErrors.DateRangeInvalid)
            .Must((query, end) => from(query) is not { } start || end is not { } last
                || last.DayNumber - start.DayNumber < SlotErrors.MaxRangeDays)
            .WithErrorCode(SlotErrors.DateRangeTooLong)
            .OverridePropertyName("to");
    }
}
