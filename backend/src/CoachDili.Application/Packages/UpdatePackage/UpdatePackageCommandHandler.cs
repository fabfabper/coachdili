using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Packages.UpdatePackage;

internal sealed class UpdatePackageCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider)
    : ICommandHandler<UpdatePackageCommand>
{
    public async Task<Result> Handle(UpdatePackageCommand command, CancellationToken cancellationToken)
    {
        var id = PackageId.From(command.PackageId);
        var package = await db.Packages.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (package is null)
        {
            return PackageErrors.NotFound(command.PackageId);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var updated = package.Update(
            command.Name,
            command.Description,
            command.SessionCount,
            command.SessionDurationMinutes,
            command.Price,
            settings.Practice.Currency,
            command.ValidityDays,
            command.IsAvailableOnline,
            command.SortOrder);
        if (updated.IsFailure)
        {
            return updated;
        }

        return package.IsActive && await db.Packages.IsUsedByOtherActivePackageAsync(package.Name, id, cancellationToken)
            ? PackageErrors.NameAlreadyInUse
            : Result.Success();
    }
}
