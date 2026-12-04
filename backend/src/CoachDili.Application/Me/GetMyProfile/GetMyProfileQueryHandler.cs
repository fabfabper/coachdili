using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Me.GetMyProfile;

internal sealed class GetMyProfileQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IQueryHandler<GetMyProfileQuery, MyProfileDto>
{
    public async Task<Result<MyProfileDto>> Handle(GetMyProfileQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } clientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var id = ClientId.From(clientId);
        var profile = await db.Clients
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new MyProfileDto(
                c.FirstName,
                c.LastName,
                c.Email,
                c.Phone,
                c.PreferredLanguage == Language.En ? "en" : "de"))
            .SingleOrDefaultAsync(cancellationToken);

        return profile is null ? ClientErrors.NotFound(clientId) : profile;
    }
}
