using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling.UpdateTimeOff;

internal sealed class UpdateTimeOffCommandHandler(IAppDbContext db) : ICommandHandler<UpdateTimeOffCommand>
{
    public async Task<Result> Handle(UpdateTimeOffCommand command, CancellationToken cancellationToken)
    {
        var id = TimeOffId.From(command.TimeOffId);
        var timeOff = await db.TimeOffs.SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        return timeOff is null
            ? TimeOffErrors.NotFound(command.TimeOffId)
            : timeOff.Update(command.Start, command.End, command.Reason);
    }
}
