using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;

namespace CoachDili.Application.Packages.CreatePackage;

internal sealed class CreatePackageCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider)
    : ICommandHandler<CreatePackageCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreatePackageCommand command, CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var created = Package.Create(
            command.Kind,
            command.Name,
            command.Description,
            command.SessionCount,
            command.SessionDurationMinutes,
            command.Price,
            settings.Practice.Currency,
            command.ValidityDays,
            command.IsAvailableOnline,
            command.SortOrder);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var package = created.Value;
        if (await db.Packages.IsUsedByOtherActivePackageAsync(package.Name, package.Id, cancellationToken))
        {
            return PackageErrors.NameAlreadyInUse;
        }

        db.Packages.Add(package);
        return package.Id.Value;
    }
}
