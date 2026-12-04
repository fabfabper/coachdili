using CoachDili.Application.Auth.ForgotPassword;
using CoachDili.Domain.Common;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Email.Templates;

internal sealed class PasswordResetEmailTemplate(IOptions<AppOptions> appOptions) : IEmailTemplate<PasswordResetEmail>
{
    public EmailContent Render(PasswordResetEmail model, Language language)
    {
        var link = appOptions.Value.BuildUrl(
            $"/reset-password?email={Uri.EscapeDataString(model.Email)}&token={Uri.EscapeDataString(model.Token)}&lang={language.ToCode()}");

        return language switch
        {
            Language.En => EmailLayout.Compose(
                language,
                "Reset your password",
                [
                    "Hello",
                    "We received a request to reset the password of your CoachDili account. Use the button below to choose a new password.",
                    "If you did not request this, you can ignore this email. Your password stays unchanged.",
                ],
                new EmailButton("Choose a new password", link)),
            _ => EmailLayout.Compose(
                language,
                "Passwort zurücksetzen",
                [
                    "Hallo",
                    "Wir haben eine Anfrage erhalten, das Passwort deines CoachDili-Kontos zurückzusetzen. Über den Button unten kannst du ein neues Passwort festlegen.",
                    "Falls du das nicht angefordert hast, kannst du diese E-Mail ignorieren. Dein Passwort bleibt unverändert.",
                ],
                new EmailButton("Neues Passwort festlegen", link)),
        };
    }
}
