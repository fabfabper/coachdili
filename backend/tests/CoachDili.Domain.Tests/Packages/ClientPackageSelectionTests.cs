using CoachDili.Domain.Packages;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Packages;

public sealed class ClientPackageSelectionTests
{
    private static readonly DateOnly _today = new(2026, 12, 8);
    private static readonly DateTimeOffset _now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SelectFor_PrefersTheSoonestExpiringPackage()
    {
        var late = Sell(validityDays: 180);
        var soon = Sell(validityDays: 30);
        var never = Sell(validityDays: null);

        ClientPackageSelection.SelectFor([never, late, soon], _today, 60).ShouldBe(soon);
    }

    [Fact]
    public void SelectFor_WithoutExpiry_PrefersTheOldestSale()
    {
        var newer = Sell(validityDays: null, soldAt: _now.AddDays(1));
        var older = Sell(validityDays: null, soldAt: _now);

        ClientPackageSelection.SelectFor([newer, older], _today, 60).ShouldBe(older);
    }

    [Fact]
    public void SelectFor_SameExpiry_PrefersTheOldestSale()
    {
        var newer = Sell(validityDays: 30, soldAt: _now.AddHours(1));
        var older = Sell(validityDays: 30, soldAt: _now);

        ClientPackageSelection.SelectFor([newer, older], _today, 60).ShouldBe(older);
    }

    [Fact]
    public void SelectFor_SkipsPackagesThatCannotCoverTheAppointment()
    {
        var exhausted = Sell(validityDays: 10, sessions: 1, kind: PackageKind.SingleSession);
        exhausted.ReserveCredit(_today, 60);
        var cancelled = Sell(validityDays: 11);
        cancelled.Cancel(false, _now);
        var expiresBeforeStart = Sell(validityDays: 1);
        var otherDuration = Sell(validityDays: 12, durationMinutes: 45);
        var usable = Sell(validityDays: null);

        ClientPackageSelection.SelectFor([exhausted, cancelled, expiresBeforeStart, otherDuration, usable], _today.AddDays(5), 60)
            .ShouldBe(usable);
    }

    [Fact]
    public void SelectFor_NoUsablePackage_ReturnsNull() =>
        ClientPackageSelection.SelectFor([Sell(validityDays: 1)], _today.AddDays(5), 60).ShouldBeNull();

    private static ClientPackage Sell(
        int? validityDays,
        DateTimeOffset? soldAt = null,
        int sessions = 10,
        int durationMinutes = 60,
        PackageKind kind = PackageKind.Package)
    {
        var builder = new PackageBuilder().WithValidityDays(validityDays).WithDuration(durationMinutes);
        builder = kind == PackageKind.SingleSession ? builder.SingleSession() : builder.WithSessions(sessions);
        return ClientPackage.SellByTrainer(new ClientBuilder().Build(), builder.Build(), null, null, soldAt ?? _now, _today).Value;
    }
}
