using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling.UpdateAvailability;

internal sealed class UpdateAvailabilityCommandHandler(IAppDbContext db) : ICommandHandler<UpdateAvailabilityCommand>
{
    public async Task<Result> Handle(UpdateAvailabilityCommand command, CancellationToken cancellationToken)
    {
        var availability = await db.WeeklyAvailability.SingleOrDefaultAsync(cancellationToken)
            ?? throw SchedulingQueries.AvailabilityMissing();

        // A concurrent save after this check is caught by the xmin concurrency token (→ 409 as well).
        if (availability.Version != command.Version)
        {
            return CommonErrors.ConcurrencyConflict;
        }

        return availability.Replace([.. command.Rules.Select(r => (r.DayOfWeek, r.StartTime, r.EndTime))]);
    }
}
