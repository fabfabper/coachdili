using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Auth.ResetPassword;

internal sealed class ResetPasswordCommandHandler(IIdentityService identityService) : ICommandHandler<ResetPasswordCommand>
{
    public Task<Result> Handle(ResetPasswordCommand command, CancellationToken cancellationToken) =>
        identityService.ResetPasswordAsync(command.Email.Trim(), command.Token, command.NewPassword, cancellationToken);
}
