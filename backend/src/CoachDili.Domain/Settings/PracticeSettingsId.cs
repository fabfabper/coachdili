using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Settings;

public readonly record struct PracticeSettingsId(Guid Value) : IStronglyTypedId<PracticeSettingsId>
{
    /// <summary>The ID of the only settings row.</summary>
    public static readonly PracticeSettingsId Singleton = new(new Guid("0193a6c4-5e77-7000-8000-000000000001"));

    public static PracticeSettingsId New() => new(Guid.CreateVersion7());

    public static PracticeSettingsId From(Guid value) => new(value);
}
