using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Packages.ActivatePackage;

internal sealed class ActivatePackageCommandHandler(IAppDbContext db) : ICommandHandler<ActivatePackageCommand>
{
    public async Task<Result> Handle(ActivatePackageCommand command, CancellationToken cancellationToken)
    {
        var id = PackageId.From(command.PackageId);
        var package = await db.Packages.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (package is null)
        {
            return PackageErrors.NotFound(command.PackageId);
        }

        if (!package.IsActive && await db.Packages.IsUsedByOtherActivePackageAsync(package.Name, id, cancellationToken))
        {
            return PackageErrors.NameAlreadyInUse;
        }

        return package.Activate();
    }
}
