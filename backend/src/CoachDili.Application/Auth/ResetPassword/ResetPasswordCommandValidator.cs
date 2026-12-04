using CoachDili.Domain.Common;
using FluentValidation;

namespace CoachDili.Application.Auth.ResetPassword;

// Password rules (length) are Identity options and are checked by IIdentityService.
internal sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(c => c.Email).NotEmpty().WithErrorCode(EmailErrors.Required.Code);
        RuleFor(c => c.Token).NotEmpty().WithErrorCode(AuthErrors.TokenRequiredCode);
        RuleFor(c => c.NewPassword).NotEmpty().WithErrorCode(AuthErrors.NewPasswordRequiredCode);
    }
}
