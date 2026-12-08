using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Packages;

public sealed class ClientPackageTests
{
    private static readonly DateOnly _today = new(2026, 12, 8);
    private static readonly DateTimeOffset _now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SellByTrainer_SnapshotsTheProduct()
    {
        var client = new ClientBuilder().Build();
        var package = new PackageBuilder().WithSessions(10).WithDuration(45).WithValidityDays(180).Build();

        var sold = ClientPackage.SellByTrainer(client, package, price: null, validFrom: null, _now, _today).Value;

        sold.ClientId.ShouldBe(client.Id);
        sold.PackageId.ShouldBe(package.Id);
        (sold.Kind, sold.Name, sold.SessionCount, sold.SessionDurationMinutes).ShouldBe((PackageKind.Package, "10er-Abo", 10, 45));
        sold.Price.ShouldBe(package.Price);
        sold.Source.ShouldBe(ClientPackageSource.TrainerSale);
        sold.SoldAt.ShouldBe(_now);
        sold.ValidFrom.ShouldBe(_today);
        sold.ValidUntil.ShouldBe(_today.AddDays(180));
        (sold.UsedCredits, sold.RemainingCredits).ShouldBe((0, 10));
        sold.GetStatus(_today).ShouldBe(ClientPackageStatus.Active);
    }

    [Fact]
    public void SellByTrainer_LaterProductChanges_DoNotAffectTheSnapshot()
    {
        var package = new PackageBuilder().Build();
        var sold = Sell(package);

        package.Update("Renamed", null, 5, 30, 1.00m, "CHF", 10, false, 0).IsSuccess.ShouldBeTrue();

        (sold.Name, sold.SessionCount, sold.SessionDurationMinutes, sold.Price.Amount).ShouldBe(("10er-Abo", 10, 60, 1000m));
    }

    [Fact]
    public void SellByTrainer_WithValidFromAndPriceOverride_UsesThem()
    {
        var validFrom = _today.AddDays(14);

        var sold = ClientPackage.SellByTrainer(new ClientBuilder().Build(), new PackageBuilder().WithValidityDays(90).Build(), 850.50m, validFrom, _now, _today).Value;

        (sold.Price.Amount, sold.Price.Currency).ShouldBe((850.50m, "CHF"));
        sold.ValidFrom.ShouldBe(validFrom);
        sold.ValidUntil.ShouldBe(validFrom.AddDays(90));
    }

    [Fact]
    public void SellByTrainer_FreeOfCharge_IsAllowed() =>
        ClientPackage.SellByTrainer(new ClientBuilder().Build(), new PackageBuilder().Build(), 0m, null, _now, _today)
            .Value.Price.Amount.ShouldBe(0m);

    [Theory]
    [InlineData("-1")]
    [InlineData("10.001")]
    [InlineData("1000000")]
    public void SellByTrainer_InvalidPriceOverride_Fails(string price)
    {
        var result = ClientPackage.SellByTrainer(
            new ClientBuilder().Build(), new PackageBuilder().Build(), decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), null, _now, _today);

        result.Error.ShouldBeOfType<ValidationError>().Errors["price"].ShouldBe([ClientPackageErrors.PriceInvalid]);
    }

    [Fact]
    public void SellByTrainer_ProductWithoutValidity_NeverExpires()
    {
        var sold = Sell(new PackageBuilder().WithValidityDays(null).Build());

        sold.ValidUntil.ShouldBeNull();
        sold.GetStatus(_today.AddYears(10)).ShouldBe(ClientPackageStatus.Active);
        sold.IsValidOn(_today.AddYears(10)).ShouldBeTrue();
    }

    [Fact]
    public void SellByTrainer_ArchivedClient_Fails() =>
        ClientPackage.SellByTrainer(new ClientBuilder().Archived().Build(), new PackageBuilder().Build(), null, null, _now, _today)
            .Error.ShouldBe(ClientErrors.Archived);

    [Fact]
    public void SellByTrainer_InactiveProduct_Fails() =>
        ClientPackage.SellByTrainer(new ClientBuilder().Build(), new PackageBuilder().Inactive().Build(), null, null, _now, _today)
            .Error.ShouldBe(PackageErrors.Inactive);

    [Fact]
    public void GetStatus_AfterValidUntil_IsExpired()
    {
        var sold = Sell(new PackageBuilder().WithValidityDays(30).Build());

        sold.GetStatus(_today.AddDays(30)).ShouldBe(ClientPackageStatus.Active);
        sold.GetStatus(_today.AddDays(31)).ShouldBe(ClientPackageStatus.Expired);
    }

    [Fact]
    public void GetStatus_NoCreditsLeft_IsExhaustedEvenWhenExpired()
    {
        var sold = Sell(new PackageBuilder().SingleSession().WithValidityDays(30).Build());
        sold.ReserveCredit(_today, 60).IsSuccess.ShouldBeTrue();

        sold.GetStatus(_today).ShouldBe(ClientPackageStatus.Exhausted);
        sold.GetStatus(_today.AddDays(31)).ShouldBe(ClientPackageStatus.Exhausted);
    }

    [Fact]
    public void GetStatus_Cancelled_TakesPrecedence()
    {
        var sold = Sell(new PackageBuilder().SingleSession().Build());
        sold.ReserveCredit(_today, 60);
        sold.ReleaseCredit();
        sold.Cancel(hasFutureScheduledAppointments: false, _now).IsSuccess.ShouldBeTrue();

        sold.GetStatus(_today.AddYears(1)).ShouldBe(ClientPackageStatus.Cancelled);
        sold.CancelledAt.ShouldBe(_now);
    }

    [Fact]
    public void ReserveAndRelease_UpdateTheCredits()
    {
        var sold = Sell(new PackageBuilder().WithSessions(2).Build());

        sold.ReserveCredit(_today, 60).IsSuccess.ShouldBeTrue();
        sold.ReserveCredit(_today, 60).IsSuccess.ShouldBeTrue();
        (sold.UsedCredits, sold.RemainingCredits).ShouldBe((2, 0));
        sold.ReserveCredit(_today, 60).Error.ShouldBe(ClientPackageErrors.NoCreditsLeft);

        sold.ReleaseCredit().IsSuccess.ShouldBeTrue();
        (sold.UsedCredits, sold.RemainingCredits).ShouldBe((1, 1));
    }

    [Fact]
    public void ReleaseCredit_NothingUsed_Fails() =>
        Sell(new PackageBuilder().Build()).ReleaseCredit().Error.ShouldBe(ClientPackageErrors.NoCreditsUsed);

    [Fact]
    public void CanCover_ChecksValidityInclusively()
    {
        var validFrom = _today.AddDays(1);
        var sold = ClientPackage.SellByTrainer(new ClientBuilder().Build(), new PackageBuilder().WithValidityDays(10).Build(), null, validFrom, _now, _today).Value;

        sold.CanCover(validFrom.AddDays(-1), 60).Error.ShouldBe(ClientPackageErrors.NotValidOnDate);
        sold.CanCover(validFrom, 60).IsSuccess.ShouldBeTrue();
        sold.CanCover(validFrom.AddDays(10), 60).IsSuccess.ShouldBeTrue();
        sold.CanCover(validFrom.AddDays(11), 60).Error.ShouldBe(ClientPackageErrors.NotValidOnDate);
    }

    [Fact]
    public void CanCover_OtherDuration_Fails() =>
        Sell(new PackageBuilder().WithDuration(60).Build()).CanCover(_today, 45).Error.ShouldBe(ClientPackageErrors.DurationMismatch);

    [Fact]
    public void CanCover_Cancelled_Fails()
    {
        var sold = Sell(new PackageBuilder().Build());
        sold.Cancel(false, _now);

        sold.CanCover(_today, 60).Error.ShouldBe(ClientPackageErrors.Cancelled);
        sold.ReserveCredit(_today, 60).IsFailure.ShouldBeTrue();
        sold.UsedCredits.ShouldBe(0);
    }

    [Fact]
    public void Extend_LaterDate_MovesValidUntilAndReopensAnExpiredPackage()
    {
        var sold = Sell(new PackageBuilder().WithValidityDays(30).Build());
        var later = _today.AddDays(60);

        sold.GetStatus(_today.AddDays(45)).ShouldBe(ClientPackageStatus.Expired);
        sold.Extend(later).IsSuccess.ShouldBeTrue();

        sold.ValidUntil.ShouldBe(later);
        sold.GetStatus(_today.AddDays(45)).ShouldBe(ClientPackageStatus.Active);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Extend_NotLater_Fails(int daysAfterCurrent)
    {
        var sold = Sell(new PackageBuilder().WithValidityDays(30).Build());

        var result = sold.Extend(_today.AddDays(30 + daysAfterCurrent));

        result.Error.ShouldBeOfType<ValidationError>().Errors["validUntil"].ShouldBe([ClientPackageErrors.ValidUntilNotLater]);
        sold.ValidUntil.ShouldBe(_today.AddDays(30));
    }

    [Fact]
    public void Extend_NoExpiry_Fails() =>
        Sell(new PackageBuilder().WithValidityDays(null).Build()).Extend(_today.AddDays(1)).Error.ShouldBe(ClientPackageErrors.NoExpiry);

    [Fact]
    public void Extend_Cancelled_Fails()
    {
        var sold = Sell(new PackageBuilder().Build());
        sold.Cancel(false, _now);

        sold.Extend(_today.AddYears(1)).Error.ShouldBe(ClientPackageErrors.Cancelled);
    }

    [Fact]
    public void Cancel_WithFutureScheduledAppointments_Fails()
    {
        var sold = Sell(new PackageBuilder().Build());

        sold.Cancel(hasFutureScheduledAppointments: true, _now).Error.ShouldBe(ClientPackageErrors.HasFutureAppointments);
        sold.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public void Cancel_Twice_Fails()
    {
        var sold = Sell(new PackageBuilder().Build());
        sold.Cancel(false, _now);

        sold.Cancel(false, _now.AddHours(1)).Error.ShouldBe(ClientPackageErrors.AlreadyCancelled);
        sold.CancelledAt.ShouldBe(_now);
    }

    private static ClientPackage Sell(Package package) =>
        ClientPackage.SellByTrainer(new ClientBuilder().Build(), package, null, null, _now, _today).Value;
}
