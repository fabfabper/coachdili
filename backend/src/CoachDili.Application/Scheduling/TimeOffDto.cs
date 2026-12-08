using System.Linq.Expressions;
using CoachDili.Domain.Scheduling;

namespace CoachDili.Application.Scheduling;

/// <summary>Trainer view of a time off; <paramref name="End"/> is exclusive.</summary>
public sealed record TimeOffDto(Guid Id, DateTimeOffset Start, DateTimeOffset End, string? Reason)
{
    internal static readonly Expression<Func<TimeOff, TimeOffDto>> Projection = t => new TimeOffDto(t.Id.Value, t.Start, t.End, t.Reason);
}
