using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.UpdateClient;

internal sealed class UpdateClientCommandHandler(
    IAppDbContext db,
    ISettingsProvider settingsProvider,
    IIdentityService identityService,
    TimeProvider clock)
    : ICommandHandler<UpdateClientCommand>
{
    public async Task<Result> Handle(UpdateClientCommand command, CancellationToken cancellationToken)
    {
        var id = ClientId.From(command.ClientId);
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(command.ClientId);
        }

        var previousEmail = client.Email;
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var updated = client.Update(
            command.FirstName,
            command.LastName,
            command.Email,
            command.Phone,
            command.DateOfBirth,
            LanguageCodes.FromCode(command.PreferredLanguage)!.Value,
            command.TrainerNotes,
            settings.Today(clock.GetUtcNow()));
        if (updated.IsFailure)
        {
            return updated;
        }

        if (await db.Clients.AnyAsync(c => c.Email == client.Email && c.Id != id, cancellationToken))
        {
            return ClientErrors.EmailAlreadyInUse;
        }

        // The login email follows the client email (docs/domain.md §4.1).
        return client.Email != previousEmail && client.UserId is { } userId
            ? await identityService.ChangeEmailAsync(userId, client.Email, cancellationToken)
            : Result.Success();
    }
}
