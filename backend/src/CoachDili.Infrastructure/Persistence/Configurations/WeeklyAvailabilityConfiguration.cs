using System.Globalization;
using System.Text.Json;
using CoachDili.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyAvailabilityConfiguration : IEntityTypeConfiguration<WeeklyAvailability>
{
    private const string _timeFormat = "HH:mm";

    public void Configure(EntityTypeBuilder<WeeklyAvailability> builder)
    {
        builder.ToTable("weekly_availability");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Version).IsRowVersion();

        // The rules are always read and replaced together, so they are one jsonb value on the single row.
        builder.Ignore(a => a.Rules);
        builder.Property<List<AvailabilityRule>>("_rules")
            .HasColumnName("rules")
            .HasColumnType("jsonb")
            .HasConversion(
                rules => Serialize(rules),
                json => Deserialize(json),
                new ValueComparer<List<AvailabilityRule>>(
                    (left, right) => left!.SequenceEqual(right!),
                    rules => rules.Aggregate(0, (hash, rule) => HashCode.Combine(hash, rule)),
                    rules => rules.ToList()));
    }

    private static string Serialize(List<AvailabilityRule> rules) => JsonSerializer.Serialize(
        rules.Select(r => new StoredRule(
            r.DayOfWeek.ToString(),
            r.StartTime.ToString(_timeFormat, CultureInfo.InvariantCulture),
            r.EndTime.ToString(_timeFormat, CultureInfo.InvariantCulture))));

    private static List<AvailabilityRule> Deserialize(string json) =>
        [.. (JsonSerializer.Deserialize<List<StoredRule>>(json) ?? []).Select(r => AvailabilityRule.Create(
            Enum.Parse<DayOfWeek>(r.Day),
            TimeOnly.ParseExact(r.Start, _timeFormat, CultureInfo.InvariantCulture),
            TimeOnly.ParseExact(r.End, _timeFormat, CultureInfo.InvariantCulture)).Value)];

    private sealed record StoredRule(string Day, string Start, string End);
}
