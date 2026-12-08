using CoachDili.Domain.Payments;
using FluentValidation;

namespace CoachDili.Application.Payments.RecordPayment;

// Field rules (amount, method, date, note) are checked by Payment.RecordManual.
internal sealed class RecordPaymentCommandValidator : AbstractValidator<RecordPaymentCommand>
{
    public RecordPaymentCommandValidator()
    {
        RuleFor(c => c.Method).IsInEnum().WithErrorCode(PaymentErrors.MethodInvalid);
    }
}
