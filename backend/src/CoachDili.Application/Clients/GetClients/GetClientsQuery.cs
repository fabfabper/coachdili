using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;

namespace CoachDili.Application.Clients.GetClients;

public enum ClientStatusFilter
{
    Active,
    Archived,
    All,
}

/// <param name="Search">Whitespace-separated terms; each must match first name, last name, email or phone.</param>
/// <param name="Sort"><c>lastName</c> (default), <c>-lastName</c>, <c>createdAt</c> or <c>-createdAt</c>.</param>
public sealed record GetClientsQuery(
    string? Search,
    ClientStatusFilter Status = ClientStatusFilter.Active,
    string? Sort = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize) : IQuery<PagedList<ClientListItemDto>>;
