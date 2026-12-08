using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Appointments.ExpireHolds;

namespace CoachDili.Infrastructure.Jobs;

/// <summary>Expires overdue pending orders and payment holds (docs/payments.md §5) through <see cref="ExpireHoldsCommand"/>.</summary>
internal sealed class HoldExpiryJob(ICommandHandler<ExpireHoldsCommand, int> handler) : IBatchProcessor
{
    public int BatchSize => 100;

    public async Task<int> ProcessOnceAsync(CancellationToken cancellationToken)
    {
        // A concurrent change (e.g. a webhook paying the order) fails the batch with a conflict; the next run retries.
        var result = await handler.Handle(new ExpireHoldsCommand(BatchSize), cancellationToken);
        return result.IsSuccess ? result.Value : 0;
    }
}
