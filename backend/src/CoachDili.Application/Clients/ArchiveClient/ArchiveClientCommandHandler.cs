using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.ArchiveClient;

internal sealed class ArchiveClientCommandHandler(IAppDbContext db) : ICommandHandler<ArchiveClientCommand>
{
    public async Task<Result> Handle(ArchiveClientCommand command, CancellationToken cancellationToken)
    {
        var id = ClientId.From(command.ClientId);
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        return client is null ? ClientErrors.NotFound(command.ClientId) : client.Archive();
    }
}
