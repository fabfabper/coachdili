using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Auth.GetCurrentUser;

internal sealed class GetCurrentUserQueryHandler(ICurrentUser currentUser, IIdentityService identityService, IAppDbContext db)
    : IQueryHandler<GetCurrentUserQuery, CurrentUserDto>
{
    public async Task<Result<CurrentUserDto>> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId
            || await identityService.GetUserAsync(userId, cancellationToken) is not { } user)
        {
            return AuthErrors.NotAuthenticated;
        }

        if (currentUser.ClientId is { } clientId)
        {
            var id = ClientId.From(clientId);
            var client = await db.Clients
                .AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => new { c.FirstName, c.LastName, c.PreferredLanguage })
                .SingleOrDefaultAsync(cancellationToken);
            if (client is not null)
            {
                return new CurrentUserDto(
                    user.UserId,
                    user.Email,
                    user.Roles,
                    clientId,
                    $"{client.FirstName} {client.LastName}",
                    client.PreferredLanguage.ToCode());
            }
        }

        // The trainer has no name or language preference: fall back to the email.
        return new CurrentUserDto(user.UserId, user.Email, user.Roles, currentUser.ClientId, user.Email, Language: null);
    }
}
