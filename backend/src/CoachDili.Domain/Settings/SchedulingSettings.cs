using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Settings;

public sealed record SchedulingSettings
{
    public static readonly IReadOnlyList<int> AllowedSlotGranularities = [15, 30, 60];

    private SchedulingSettings(
        int cancellationDeadlineHours,
        int minBookingLeadTimeHours,
        int maxBookingHorizonDays,
        int bufferMinutes,
        int slotGranularityMinutes,
        int maxOpenBookingsPerClient,
        bool clientSelfBookingEnabled)
    {
        CancellationDeadlineHours = cancellationDeadlineHours;
        MinBookingLeadTimeHours = minBookingLeadTimeHours;
        MaxBookingHorizonDays = maxBookingHorizonDays;
        BufferMinutes = bufferMinutes;
        SlotGranularityMinutes = slotGranularityMinutes;
        MaxOpenBookingsPerClient = maxOpenBookingsPerClient;
        ClientSelfBookingEnabled = clientSelfBookingEnabled;
    }

    public int CancellationDeadlineHours { get; }

    public int MinBookingLeadTimeHours { get; }

    public int MaxBookingHorizonDays { get; }

    public int BufferMinutes { get; }

    public int SlotGranularityMinutes { get; }

    public int MaxOpenBookingsPerClient { get; }

    public bool ClientSelfBookingEnabled { get; }

    public static SchedulingSettings Default { get; } = new(24, 24, 56, 15, 30, 4, true);

    public static Result<SchedulingSettings> Create(
        int cancellationDeadlineHours,
        int minBookingLeadTimeHours,
        int maxBookingHorizonDays,
        int bufferMinutes,
        int slotGranularityMinutes,
        int maxOpenBookingsPerClient,
        bool clientSelfBookingEnabled)
    {
        var errors = new FieldErrors("scheduling")
            .Require(cancellationDeadlineHours is >= 0 and <= 168, "cancellationDeadlineHours", SettingsErrors.OutOfRange)
            .Require(minBookingLeadTimeHours is >= 0 and <= 168, "minBookingLeadTimeHours", SettingsErrors.OutOfRange)
            .Require(maxBookingHorizonDays is >= 1 and <= 365, "maxBookingHorizonDays", SettingsErrors.OutOfRange)
            .Require(bufferMinutes is >= 0 and <= 120, "bufferMinutes", SettingsErrors.OutOfRange)
            .Require(bufferMinutes % 5 == 0, "bufferMinutes", SettingsErrors.BufferNotMultipleOfFive)
            .Require(AllowedSlotGranularities.Contains(slotGranularityMinutes), "slotGranularityMinutes", SettingsErrors.SlotGranularityInvalid)
            .Require(maxOpenBookingsPerClient is >= 1 and <= 50, "maxOpenBookingsPerClient", SettingsErrors.OutOfRange);

        return errors.HasErrors
            ? errors.ToError()
            : new SchedulingSettings(
                cancellationDeadlineHours,
                minBookingLeadTimeHours,
                maxBookingHorizonDays,
                bufferMinutes,
                slotGranularityMinutes,
                maxOpenBookingsPerClient,
                clientSelfBookingEnabled);
    }
}
