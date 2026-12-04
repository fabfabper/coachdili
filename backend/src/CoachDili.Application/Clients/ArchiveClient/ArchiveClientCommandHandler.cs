using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.ArchiveClient;

internal sealed class ArchiveClientCommandHandler(IAppDbContext db, IIdentityService identityService)
    : ICommandHandler<ArchiveClientCommand>
{
    public async Task<Result> Handle(ArchiveClientCommand command, CancellationToken cancellationToken)
    {
        var id = ClientId.From(command.ClientId);
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(command.ClientId);
        }

        var result = client.Archive();
        if (result.IsSuccess && client.UserId is { } userId)
        {
            await identityService.SetLoginBlockedAsync(userId, blocked: true, cancellationToken);
        }

        return result;
    }
}
