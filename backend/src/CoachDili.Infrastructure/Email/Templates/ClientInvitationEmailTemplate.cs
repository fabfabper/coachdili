using CoachDili.Application.Clients.InviteClient;
using CoachDili.Domain.Common;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class ClientInvitationEmailTemplate(IOptions<AppOptions> appOptions) : IEmailTemplate<ClientInvitationEmail>
{
    public EmailContent Render(ClientInvitationEmail model, Language language)
    {
        var link = appOptions.Value.BuildUrl(
            $"/invitation?userId={model.UserId}&token={Uri.EscapeDataString(model.Token)}&lang={language.ToCode()}");

        return language switch
        {
            Language.En => EmailLayout.Compose(
                language,
                "Your invitation to CoachDili",
                [
                    $"Hello {model.FirstName}",
                    "Your trainer has invited you to CoachDili. There you can buy training packages, book sessions and see your appointments.",
                    "Use the button below to choose a password and activate your account. The link is valid for 7 days.",
                ],
                new EmailButton("Activate account", link)),
            _ => EmailLayout.Compose(
                language,
                "Deine Einladung zu CoachDili",
                [
                    $"Hallo {model.FirstName}",
                    "Dein Trainer hat dich zu CoachDili eingeladen. Dort kannst du Trainingspakete kaufen, Termine buchen und deine Termine sehen.",
                    "Über den Button unten legst du ein Passwort fest und aktivierst dein Konto. Der Link ist 7 Tage gültig.",
                ],
                new EmailButton("Konto aktivieren", link)),
        };
    }
}
