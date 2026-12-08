using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.CreateTimeOff;

public sealed record CreateTimeOffCommand(DateTimeOffset Start, DateTimeOffset End, string? Reason) : ICommand<Guid>;
