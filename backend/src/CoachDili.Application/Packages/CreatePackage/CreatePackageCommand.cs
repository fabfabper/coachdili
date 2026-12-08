using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Packages;

namespace CoachDili.Application.Packages.CreatePackage;

/// <param name="Price">Amount in the practice currency.</param>
public sealed record CreatePackageCommand(
    PackageKind Kind,
    string Name,
    string? Description,
    int SessionCount,
    int SessionDurationMinutes,
    decimal Price,
    int? ValidityDays,
    bool IsAvailableOnline,
    int SortOrder) : ICommand<Guid>;
