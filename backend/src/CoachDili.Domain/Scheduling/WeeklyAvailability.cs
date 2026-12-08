using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Scheduling;

/// <summary>
/// The trainer's weekly availability (docs/domain.md §4.7). There is exactly one row
/// (<see cref="WeeklyAvailabilityId.Singleton"/>); the rules are always replaced as a whole, so the
/// no-overlap invariant is checked across all of them and concurrent edits are caught by <see cref="Version"/>.
/// </summary>
public sealed class WeeklyAvailability : AggregateRoot<WeeklyAvailabilityId>, IAuditable
{
    public const int MaxRules = 50;

    private List<AvailabilityRule> _rules = [];

    private WeeklyAvailability(WeeklyAvailabilityId id)
        : base(id)
    {
    }

    private WeeklyAvailability()
    {
    }

    /// <summary>Sorted by day (Monday first), then start time.</summary>
    public IReadOnlyList<AvailabilityRule> Rules => _rules.AsReadOnly();

    /// <summary>Optimistic concurrency token (PostgreSQL <c>xmin</c>).</summary>
    public uint Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    /// <summary>No availability: clients cannot book until the trainer adds rules.</summary>
    public static WeeklyAvailability CreateEmpty() => new(WeeklyAvailabilityId.Singleton);

    /// <summary>
    /// Replaces all rules. Errors are reported per rule as <c>rules[i].field</c> (index into <paramref name="rules"/>).
    /// </summary>
    public Result Replace(IReadOnlyList<(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime)> rules)
    {
        var errors = new FieldErrors();
        if (rules.Count > MaxRules)
        {
            return errors.Add("rules", AvailabilityErrors.TooManyRules).ToError();
        }

        var candidates = new List<(int Index, AvailabilityRule Rule)>();
        for (var i = 0; i < rules.Count; i++)
        {
            var (day, start, end) = rules[i];
            var rule = AvailabilityRule.Create(day, start, end);
            if (rule.IsSuccess)
            {
                candidates.Add((i, rule.Value));
            }
            else if (rule.Error is ValidationError validation)
            {
                foreach (var (field, codes) in validation.Errors)
                {
                    foreach (var code in codes)
                    {
                        errors.Add($"rules[{i}].{field}", code);
                    }
                }
            }
        }

        foreach (var (index, rule) in candidates)
        {
            if (candidates.Any(other => other.Index < index && other.Rule.Overlaps(rule)))
            {
                errors.Add($"rules[{index}].startTime", AvailabilityErrors.Overlap);
            }
        }

        if (errors.HasErrors)
        {
            return errors.ToError();
        }

        _rules = candidates
            .Select(c => c.Rule)
            .OrderBy(r => AvailabilityRule.WeekOrder(r.DayOfWeek))
            .ThenBy(r => r.StartTime)
            .ToList();
        return Result.Success();
    }
}
