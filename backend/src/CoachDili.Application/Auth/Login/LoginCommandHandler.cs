using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Auth.Login;

internal sealed class LoginCommandHandler(ISignInService signInService) : ICommandHandler<LoginCommand>
{
    public async Task<Result> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var outcome = await signInService.PasswordSignInAsync(
            command.Email.Trim(), command.Password, command.RememberMe, cancellationToken);

        return outcome switch
        {
            SignInOutcome.Succeeded => Result.Success(),
            SignInOutcome.LockedOut => AuthErrors.LockedOut,
            _ => AuthErrors.InvalidCredentials,
        };
    }
}
