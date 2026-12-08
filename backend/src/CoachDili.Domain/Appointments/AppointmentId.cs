using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Appointments;

public readonly record struct AppointmentId(Guid Value) : IStronglyTypedId<AppointmentId>
{
    public static AppointmentId New() => new(Guid.CreateVersion7());

    public static AppointmentId From(Guid value) => new(value);
}
