using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Me.UpdateMyProfile;

internal sealed class UpdateMyProfileCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : ICommandHandler<UpdateMyProfileCommand>
{
    public async Task<Result> Handle(UpdateMyProfileCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } clientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var id = ClientId.From(clientId);
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        return client is null
            ? ClientErrors.NotFound(clientId)
            : client.UpdateProfile(command.Phone, LanguageCodes.FromCode(command.PreferredLanguage)!.Value);
    }
}
