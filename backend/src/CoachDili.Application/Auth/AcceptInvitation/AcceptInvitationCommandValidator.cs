using FluentValidation;

namespace CoachDili.Application.Auth.AcceptInvitation;

// Password rules (length) are Identity options and are checked by IIdentityService.
internal sealed class AcceptInvitationCommandValidator : AbstractValidator<AcceptInvitationCommand>
{
    public AcceptInvitationCommandValidator()
    {
        RuleFor(c => c.Token).NotEmpty().WithErrorCode(AuthErrors.TokenRequiredCode);
        RuleFor(c => c.Password).NotEmpty().WithErrorCode(AuthErrors.PasswordRequiredCode);
    }
}
