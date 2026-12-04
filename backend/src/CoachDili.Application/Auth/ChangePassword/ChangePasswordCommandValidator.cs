using FluentValidation;

namespace CoachDili.Application.Auth.ChangePassword;

internal sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(c => c.CurrentPassword).NotEmpty().WithErrorCode(AuthErrors.PasswordRequiredCode);
        RuleFor(c => c.NewPassword).NotEmpty().WithErrorCode(AuthErrors.NewPasswordRequiredCode);
    }
}
