using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Auth.Logout;

internal sealed class LogoutCommandHandler(ISignInService signInService) : ICommandHandler<LogoutCommand>
{
    public async Task<Result> Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        await signInService.SignOutAsync();
        return Result.Success();
    }
}
