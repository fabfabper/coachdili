using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.ClientPackages.SellPackage;

internal sealed class SellPackageCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : ICommandHandler<SellPackageCommand, Guid>
{
    public async Task<Result<Guid>> Handle(SellPackageCommand command, CancellationToken cancellationToken)
    {
        var clientId = ClientId.From(command.ClientId);
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(command.ClientId);
        }

        var packageId = PackageId.From(command.PackageId);
        var package = await db.Packages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == packageId, cancellationToken);
        if (package is null)
        {
            return PackageErrors.NotFound(command.PackageId);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var sold = ClientPackage.SellByTrainer(client, package, command.Price, command.ValidFrom, now, settings.Today(now));
        if (sold.IsFailure)
        {
            return sold.Error;
        }

        db.ClientPackages.Add(sold.Value);
        return sold.Value.Id.Value;
    }
}
