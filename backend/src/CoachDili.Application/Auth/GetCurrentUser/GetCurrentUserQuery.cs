using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Auth.GetCurrentUser;

public sealed record GetCurrentUserQuery : IQuery<CurrentUserDto>;
