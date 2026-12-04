using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.CreateClient;

internal sealed class CreateClientCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : ICommandHandler<CreateClientCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateClientCommand command, CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var language = LanguageCodes.FromCode(command.PreferredLanguage) ?? settings.DefaultLanguage;

        var created = Client.Create(
            command.FirstName,
            command.LastName,
            command.Email,
            command.Phone,
            command.DateOfBirth,
            language,
            command.TrainerNotes,
            settings.Today(clock.GetUtcNow()));
        if (created.IsFailure)
        {
            return created.Error;
        }

        var client = created.Value;
        if (await db.Clients.AnyAsync(c => c.Email == client.Email, cancellationToken))
        {
            return ClientErrors.EmailAlreadyInUse;
        }

        db.Clients.Add(client);
        return client.Id.Value;
    }
}
