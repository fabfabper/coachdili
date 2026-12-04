using CoachDili.Application.Clients;
using FluentValidation;

namespace CoachDili.Application.Me.UpdateMyProfile;

// The phone format is checked by Client.UpdateProfile.
internal sealed class UpdateMyProfileCommandValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateMyProfileCommandValidator()
    {
        RuleFor(c => c.PreferredLanguage).NotEmpty().WithErrorCode(ClientLanguage.Invalid).ValidLanguage();
    }
}
