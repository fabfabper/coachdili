using CoachDili.Application.Abstractions.Settings;

namespace CoachDili.Infrastructure.Settings;

/// <summary>
/// No products, orders or payments exist yet. M3 must extend this with queries over those tables
/// (docs/settings.md: the currency is read-only once any of them exists).
/// </summary>
internal sealed class CurrencyUsage : ICurrencyUsage
{
    public Task<bool> IsInUseAsync(CancellationToken cancellationToken) => Task.FromResult(false);
}
