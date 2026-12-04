using CoachDili.Domain.Common;
using FluentValidation;

namespace CoachDili.Application.Auth.Login;

internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(c => c.Email).NotEmpty().WithErrorCode(EmailErrors.Required.Code);
        RuleFor(c => c.Password).NotEmpty().WithErrorCode(AuthErrors.PasswordRequiredCode);
    }
}
