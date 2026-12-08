using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Packages.DeactivatePackage;

internal sealed class DeactivatePackageCommandHandler(IAppDbContext db) : ICommandHandler<DeactivatePackageCommand>
{
    public async Task<Result> Handle(DeactivatePackageCommand command, CancellationToken cancellationToken)
    {
        var id = PackageId.From(command.PackageId);
        var package = await db.Packages.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        return package is null ? PackageErrors.NotFound(command.PackageId) : package.Deactivate();
    }
}
