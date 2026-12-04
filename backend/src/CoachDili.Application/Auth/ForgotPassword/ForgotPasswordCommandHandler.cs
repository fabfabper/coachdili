using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Common;

namespace CoachDili.Application.Auth.ForgotPassword;

/// <summary>Always succeeds, so the response never reveals whether the email has an account.</summary>
internal sealed class ForgotPasswordCommandHandler(IIdentityService identityService, IEmailSender emailSender)
    : ICommandHandler<ForgotPasswordCommand>
{
    public async Task<Result> Handle(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var reset = await identityService.GeneratePasswordResetTokenAsync(command.Email.Trim(), cancellationToken);
        if (reset is not null)
        {
            emailSender.Enqueue(reset.Email, command.Language ?? Language.De, new PasswordResetEmail(reset.Email, reset.Token));
        }

        return Result.Success();
    }
}
