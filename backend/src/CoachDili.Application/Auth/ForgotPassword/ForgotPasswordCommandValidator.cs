using CoachDili.Domain.Common;
using FluentValidation;

namespace CoachDili.Application.Auth.ForgotPassword;

internal sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(c => c.Email).NotEmpty().WithErrorCode(EmailErrors.Required.Code);
        RuleFor(c => c.Email).MaximumLength(Email.MaxLength).WithErrorCode(EmailErrors.TooLong.Code);
    }
}
