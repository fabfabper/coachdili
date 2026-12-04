using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.ReactivateClient;

internal sealed class ReactivateClientCommandHandler(IAppDbContext db) : ICommandHandler<ReactivateClientCommand>
{
    public async Task<Result> Handle(ReactivateClientCommand command, CancellationToken cancellationToken)
    {
        var id = ClientId.From(command.ClientId);
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        return client is null ? ClientErrors.NotFound(command.ClientId) : client.Reactivate();
    }
}
