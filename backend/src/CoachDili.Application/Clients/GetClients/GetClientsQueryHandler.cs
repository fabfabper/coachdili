using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Clients.GetClients;

internal sealed class GetClientsQueryHandler(IAppDbContext db) : IQueryHandler<GetClientsQuery, PagedList<ClientListItemDto>>
{
    private const string _likeEscape = "\\";

    public static readonly IReadOnlySet<string> SortOptions = new HashSet<string>(StringComparer.Ordinal)
    {
        "lastName", "-lastName", "createdAt", "-createdAt",
    };

    public async Task<Result<PagedList<ClientListItemDto>>> Handle(GetClientsQuery query, CancellationToken cancellationToken)
    {
        var clients = db.Clients.AsNoTracking();

        clients = query.Status switch
        {
            ClientStatusFilter.Active => clients.Where(c => c.Status == ClientStatus.Active),
            ClientStatusFilter.Archived => clients.Where(c => c.Status == ClientStatus.Archived),
            _ => clients,
        };

        // EF translates ToLower() to SQL lower(); the .NET culture is irrelevant there.
#pragma warning disable CA1304, CA1311
        foreach (var pattern in SearchPatterns(query.Search))
        {
            clients = clients.Where(c =>
                EF.Functions.Like(c.FirstName.ToLower(), pattern, _likeEscape) ||
                EF.Functions.Like(c.LastName.ToLower(), pattern, _likeEscape) ||
                EF.Functions.Like(c.Email, pattern, _likeEscape) ||
                (c.Phone != null && EF.Functions.Like(c.Phone, pattern, _likeEscape)));
        }
#pragma warning restore CA1304, CA1311

        clients = query.Sort switch
        {
            "-lastName" => clients.OrderByDescending(c => c.LastName).ThenByDescending(c => c.FirstName).ThenBy(c => c.Id),
            "createdAt" => clients.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            "-createdAt" => clients.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id),
            _ => clients.OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id),
        };

        var items = clients.Select(c => new ClientListItemDto(
            c.Id.Value, c.FirstName, c.LastName, c.Email, c.Phone, c.Status, c.InvitationStatus));

        return await items.ToPagedListAsync(query.Page, query.PageSize, cancellationToken);
    }

    // Case-insensitive "contains" per term; LIKE wildcards in the input are matched literally.
    private static IEnumerable<string> SearchPatterns(string? search) =>
        (search?.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [])
        .Select(term => $"%{term.Replace(_likeEscape, _likeEscape + _likeEscape, StringComparison.Ordinal)
            .Replace("%", _likeEscape + "%", StringComparison.Ordinal)
            .Replace("_", _likeEscape + "_", StringComparison.Ordinal)}%");
}
