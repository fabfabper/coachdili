using FluentValidation;

namespace CoachDili.Application.Clients.CreateClient;

// Field rules (required, lengths, formats) are checked by Client.Create.
internal sealed class CreateClientCommandValidator : AbstractValidator<CreateClientCommand>
{
    public CreateClientCommandValidator()
    {
        RuleFor(c => c.PreferredLanguage).ValidLanguage();
    }
}
