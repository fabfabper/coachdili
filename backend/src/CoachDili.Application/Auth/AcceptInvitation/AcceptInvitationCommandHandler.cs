using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Auth.AcceptInvitation;

internal sealed class AcceptInvitationCommandHandler(
    IAppDbContext db,
    IIdentityService identityService,
    ISignInService signInService)
    : ICommandHandler<AcceptInvitationCommand>
{
    public async Task<Result> Handle(AcceptInvitationCommand command, CancellationToken cancellationToken)
    {
        var client = await db.Clients.SingleOrDefaultAsync(c => c.UserId == command.UserId, cancellationToken);

        // Anonymous endpoint: every unusable link looks the same.
        if (client is null || client.IsArchived || client.InvitationStatus != InvitationStatus.Pending)
        {
            return AuthErrors.InvalidToken();
        }

        var accepted = await identityService.AcceptInvitationAsync(command.UserId, command.Token, command.Password, cancellationToken);
        if (accepted.IsFailure)
        {
            return accepted;
        }

        var result = client.AcceptInvitation();
        if (result.IsFailure)
        {
            return result;
        }

        await signInService.SignInAsync(command.UserId, cancellationToken);
        return Result.Success();
    }
}
