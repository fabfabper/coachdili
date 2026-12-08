using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Payments.VoidPayment;

internal sealed class VoidPaymentCommandHandler(IAppDbContext db, TimeProvider clock) : ICommandHandler<VoidPaymentCommand>
{
    public async Task<Result> Handle(VoidPaymentCommand command, CancellationToken cancellationToken)
    {
        var id = PaymentId.From(command.PaymentId);
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        return payment is null ? PaymentErrors.NotFound(command.PaymentId) : payment.Void(command.Reason, clock.GetUtcNow());
    }
}
