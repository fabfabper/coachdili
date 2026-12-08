using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling.DeleteTimeOff;

internal sealed class DeleteTimeOffCommandHandler(IAppDbContext db) : ICommandHandler<DeleteTimeOffCommand>
{
    public async Task<Result> Handle(DeleteTimeOffCommand command, CancellationToken cancellationToken)
    {
        var id = TimeOffId.From(command.TimeOffId);
        var timeOff = await db.TimeOffs.SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (timeOff is null)
        {
            return TimeOffErrors.NotFound(command.TimeOffId);
        }

        db.TimeOffs.Remove(timeOff);
        return Result.Success();
    }
}
