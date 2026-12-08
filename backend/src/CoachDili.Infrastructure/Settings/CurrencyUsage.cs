using CoachDili.Application.Abstractions.Settings;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Infrastructure.Settings;

/// <summary>
/// The currency is read-only once any product, order or payment exists (docs/settings.md).
/// </summary>
internal sealed class CurrencyUsage(AppDbContext db) : ICurrencyUsage
{
    public async Task<bool> IsInUseAsync(CancellationToken cancellationToken) =>
        await db.Packages.AnyAsync(cancellationToken)
        || await db.Orders.AnyAsync(cancellationToken)
        || await db.Payments.AnyAsync(cancellationToken);
}
