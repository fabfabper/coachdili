using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Me.GetMyPackages;

/// <summary>The signed-in client's ClientPackages (cancelled ones included), newest sale first.</summary>
public sealed record GetMyPackagesQuery : IQuery<IReadOnlyList<MyPackageDto>>;
