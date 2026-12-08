using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;

namespace CoachDili.Application.Scheduling.GetTimeOffs;

/// <summary>Time off ordered by start. Without <paramref name="IncludePast"/> only entries that have not ended yet.</summary>
public sealed record GetTimeOffsQuery(bool IncludePast = false, int Page = 1, int PageSize = Paging.DefaultPageSize)
    : IQuery<PagedList<TimeOffDto>>;
