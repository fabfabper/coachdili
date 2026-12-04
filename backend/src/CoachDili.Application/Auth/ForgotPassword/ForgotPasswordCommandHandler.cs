using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Auth.ForgotPassword;

/// <summary>Always succeeds, so the response never reveals whether the email has an account.</summary>
internal sealed class ForgotPasswordCommandHandler(
    IIdentityService identityService,
    IEmailSender emailSender,
    ISettingsProvider settingsProvider)
    : ICommandHandler<ForgotPasswordCommand>
{
    public async Task<Result> Handle(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var reset = await identityService.GeneratePasswordResetTokenAsync(command.Email.Trim(), cancellationToken);
        if (reset is not null)
        {
            var language = command.Language ?? (await settingsProvider.GetAsync(cancellationToken)).DefaultLanguage;
            emailSender.Enqueue(reset.Email, language, new PasswordResetEmail(reset.Email, reset.Token));
        }

        return Result.Success();
    }
}
