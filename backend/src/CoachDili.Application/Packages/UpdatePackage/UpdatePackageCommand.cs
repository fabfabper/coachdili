using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Packages.UpdatePackage;

/// <param name="Price">Amount in the practice currency.</param>
public sealed record UpdatePackageCommand(
    Guid PackageId,
    string Name,
    string? Description,
    int SessionCount,
    int SessionDurationMinutes,
    decimal Price,
    int? ValidityDays,
    bool IsAvailableOnline,
    int SortOrder) : ICommand;
