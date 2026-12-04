using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Auth.GetCurrentUser;

internal sealed class GetCurrentUserQueryHandler(ICurrentUser currentUser, IIdentityService identityService)
    : IQueryHandler<GetCurrentUserQuery, CurrentUserDto>
{
    public async Task<Result<CurrentUserDto>> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId
            || await identityService.GetUserAsync(userId, cancellationToken) is not { } user)
        {
            return AuthErrors.NotAuthenticated;
        }

        // Until clients exist (M2) there is no name or language preference to show: fall back to the email.
        return new CurrentUserDto(user.UserId, user.Email, user.Roles, currentUser.ClientId, user.Email, Language: null);
    }
}
