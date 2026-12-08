using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.UpdateTimeOff;

public sealed record UpdateTimeOffCommand(Guid TimeOffId, DateTimeOffset Start, DateTimeOffset End, string? Reason) : ICommand;
