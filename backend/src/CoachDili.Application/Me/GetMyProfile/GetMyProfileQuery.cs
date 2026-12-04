using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Me.GetMyProfile;

/// <summary>The signed-in client's own profile.</summary>
public sealed record GetMyProfileQuery : IQuery<MyProfileDto>;
