using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.InviteClient;

internal sealed class InviteClientCommandHandler(
    IAppDbContext db,
    IIdentityService identityService,
    IEmailSender emailSender,
    TimeProvider clock)
    : ICommandHandler<InviteClientCommand>
{
    public async Task<Result> Handle(InviteClientCommand command, CancellationToken cancellationToken)
    {
        var id = ClientId.From(command.ClientId);
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(command.ClientId);
        }

        // Checked before the login is created, so a rejected invitation leaves no orphaned user behind.
        var allowed = client.CanBeInvited();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        var invitation = await identityService.CreateInvitationAsync(client.UserId, client.Email, client.Id.Value, cancellationToken);
        if (invitation.IsFailure)
        {
            return invitation;
        }

        var invited = client.Invite(invitation.Value.UserId, clock.GetUtcNow());
        if (invited.IsFailure)
        {
            return invited;
        }

        emailSender.Enqueue(
            client.Email,
            client.PreferredLanguage,
            new ClientInvitationEmail(client.FirstName, invitation.Value.UserId, invitation.Value.Token));
        return Result.Success();
    }
}
