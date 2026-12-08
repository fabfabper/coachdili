using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.DeleteTimeOff;

public sealed record DeleteTimeOffCommand(Guid TimeOffId) : ICommand;
