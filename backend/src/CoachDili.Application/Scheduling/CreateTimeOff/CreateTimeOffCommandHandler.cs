using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Scheduling;

namespace CoachDili.Application.Scheduling.CreateTimeOff;

// Field rules are checked by TimeOff.Create.
internal sealed class CreateTimeOffCommandHandler(IAppDbContext db) : ICommandHandler<CreateTimeOffCommand, Guid>
{
    public Task<Result<Guid>> Handle(CreateTimeOffCommand command, CancellationToken cancellationToken)
    {
        var created = TimeOff.Create(command.Start, command.End, command.Reason);
        if (created.IsFailure)
        {
            return Task.FromResult<Result<Guid>>(created.Error);
        }

        db.TimeOffs.Add(created.Value);
        return Task.FromResult<Result<Guid>>(created.Value.Id.Value);
    }
}
