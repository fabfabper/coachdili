using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.GetAvailability;

public sealed record GetAvailabilityQuery : IQuery<AvailabilityDto>;
