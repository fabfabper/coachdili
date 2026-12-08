using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.ClientPackages.ExtendClientPackage;

internal sealed class ExtendClientPackageCommandHandler(IAppDbContext db) : ICommandHandler<ExtendClientPackageCommand>
{
    public async Task<Result> Handle(ExtendClientPackageCommand command, CancellationToken cancellationToken)
    {
        var id = ClientPackageId.From(command.ClientPackageId);
        var clientPackage = await db.ClientPackages.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (clientPackage is null)
        {
            return ClientPackageErrors.NotFound(command.ClientPackageId);
        }

        // A concurrent save after this check is caught by the xmin concurrency token (→ 409 as well).
        return clientPackage.Version != command.Version
            ? CommonErrors.ConcurrencyConflict
            : clientPackage.Extend(command.ValidUntil);
    }
}
