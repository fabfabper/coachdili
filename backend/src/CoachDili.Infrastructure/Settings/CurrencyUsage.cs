using CoachDili.Application.Abstractions.Settings;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Infrastructure.Settings;

/// <summary>
/// The currency is read-only once any product, order or payment exists (docs/settings.md).
/// Orders and payments must be added here when they are introduced (M3-3, M3-6).
/// </summary>
internal sealed class CurrencyUsage(AppDbContext db) : ICurrencyUsage
{
    public Task<bool> IsInUseAsync(CancellationToken cancellationToken) => db.Packages.AnyAsync(cancellationToken);
}
