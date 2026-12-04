using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Auth.ChangePassword;

internal sealed class ChangePasswordCommandHandler(
    ICurrentUser currentUser,
    IIdentityService identityService,
    ISignInService signInService) : ICommandHandler<ChangePasswordCommand>
{
    public async Task<Result> Handle(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return AuthErrors.NotAuthenticated;
        }

        var result = await identityService.ChangePasswordAsync(userId, command.CurrentPassword, command.NewPassword, cancellationToken);
        if (result.IsFailure)
        {
            return result;
        }

        // The new security stamp signs out other sessions; keep this one signed in.
        await signInService.RefreshSignInAsync(cancellationToken);
        return Result.Success();
    }
}
