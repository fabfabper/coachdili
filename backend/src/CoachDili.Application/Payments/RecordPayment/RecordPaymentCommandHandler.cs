using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Payments.RecordPayment;

internal sealed class RecordPaymentCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : ICommandHandler<RecordPaymentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RecordPaymentCommand command, CancellationToken cancellationToken)
    {
        var clientId = ClientId.From(command.ClientId);
        if (!await db.Clients.AnyAsync(c => c.Id == clientId, cancellationToken))
        {
            return ClientErrors.NotFound(command.ClientId);
        }

        ClientPackage? clientPackage = null;
        if (command.ClientPackageId is { } rawId)
        {
            // A ClientPackage of another client is reported as not found.
            var clientPackageId = ClientPackageId.From(rawId);
            clientPackage = await db.ClientPackages.AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == clientPackageId && p.ClientId == clientId, cancellationToken);
            if (clientPackage is null)
            {
                return ClientPackageErrors.NotFound(rawId);
            }
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var recorded = Payment.RecordManual(
            clientId,
            clientPackage,
            command.Amount,
            settings.Practice.Currency,
            command.Method,
            command.PaidAt,
            command.Note,
            settings.Today(clock.GetUtcNow()));
        if (recorded.IsFailure)
        {
            return recorded.Error;
        }

        db.Payments.Add(recorded.Value);
        return recorded.Value.Id.Value;
    }
}
