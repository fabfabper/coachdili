using FluentValidation;

namespace CoachDili.Application.Clients.UpdateClient;

// Field rules (required, lengths, formats) are checked by Client.Update.
internal sealed class UpdateClientCommandValidator : AbstractValidator<UpdateClientCommand>
{
    public UpdateClientCommandValidator()
    {
        RuleFor(c => c.PreferredLanguage).NotEmpty().WithErrorCode(ClientLanguage.Invalid).ValidLanguage();
    }
}
