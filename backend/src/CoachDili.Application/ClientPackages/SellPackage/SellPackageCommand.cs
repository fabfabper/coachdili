using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.ClientPackages.SellPackage;

/// <param name="Price">Override of the product price (discount, 0 allowed); null = the product price.</param>
/// <param name="ValidFrom">Start of validity in the practice time zone; null = today.</param>
public sealed record SellPackageCommand(Guid ClientId, Guid PackageId, decimal? Price, DateOnly? ValidFrom) : ICommand<Guid>;
