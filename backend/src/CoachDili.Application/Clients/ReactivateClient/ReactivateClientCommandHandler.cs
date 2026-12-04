using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.ReactivateClient;

internal sealed class ReactivateClientCommandHandler(IAppDbContext db, IIdentityService identityService)
    : ICommandHandler<ReactivateClientCommand>
{
    public async Task<Result> Handle(ReactivateClientCommand command, CancellationToken cancellationToken)
    {
        var id = ClientId.From(command.ClientId);
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(command.ClientId);
        }

        var result = client.Reactivate();
        if (result.IsSuccess && client.UserId is { } userId)
        {
            await identityService.SetLoginBlockedAsync(userId, blocked: false, cancellationToken);
        }

        return result;
    }
}
