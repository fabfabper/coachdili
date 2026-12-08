using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Common;
using CoachDili.Application.Payments;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.GetClientById;

internal sealed class GetClientByIdQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider) : IQueryHandler<GetClientByIdQuery, ClientDetailsDto>
{
    public async Task<Result<ClientDetailsDto>> Handle(GetClientByIdQuery query, CancellationToken cancellationToken)
    {
        var id = ClientId.From(query.ClientId);
        var client = await db.Clients
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new ClientDetailsDto(
                c.Id.Value,
                c.FirstName,
                c.LastName,
                c.Email,
                c.Phone,
                c.DateOfBirth,
                c.PreferredLanguage == Language.En ? "en" : "de",
                c.TrainerNotes,
                c.Status,
                c.InvitationStatus,
                c.InvitedAt,
                c.CreatedAt,
                new MoneyDto(0m, string.Empty)))
            .SingleOrDefaultAsync(cancellationToken);

        if (client is null)
        {
            return ClientErrors.NotFound(query.ClientId);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var outstanding = await Outstanding.ForClientAsync(db, id, cancellationToken);
        return client with { OutstandingAmount = new MoneyDto(outstanding, settings.Practice.Currency) };
    }
}
