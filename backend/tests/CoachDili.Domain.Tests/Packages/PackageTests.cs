using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Shouldly;

namespace CoachDili.Domain.Tests.Packages;

public sealed class PackageTests
{
    [Fact]
    public void Create_ValidPackage_IsActiveAndNormalized()
    {
        var package = Package.Create(PackageKind.Package, "  10er-Abo ", "  Ten sessions ", 10, 60, 1200.50m, "chf", 180, true, 3).Value;

        package.Id.Value.ShouldNotBe(Guid.Empty);
        package.Kind.ShouldBe(PackageKind.Package);
        package.Name.ShouldBe("10er-Abo");
        package.Description.ShouldBe("Ten sessions");
        package.SessionCount.ShouldBe(10);
        package.SessionDurationMinutes.ShouldBe(60);
        (package.Price.Amount, package.Price.Currency).ShouldBe((1200.50m, "CHF"));
        package.ValidityDays.ShouldBe(180);
        package.IsActive.ShouldBeTrue();
        package.IsAvailableOnline.ShouldBeTrue();
        package.SortOrder.ShouldBe(3);
    }

    [Fact]
    public void Create_SingleSessionWithoutExpiry_IsValid()
    {
        var package = Create(PackageKind.SingleSession, sessionCount: 1, validityDays: null, description: " ");

        package.SessionCount.ShouldBe(1);
        package.ValidityDays.ShouldBeNull();
        package.Description.ShouldBeNull();
    }

    [Theory]
    [InlineData(PackageKind.SingleSession, 0)]
    [InlineData(PackageKind.SingleSession, 2)]
    [InlineData(PackageKind.Package, 1)]
    [InlineData(PackageKind.Package, 101)]
    public void Create_SessionCountOutOfRangeForKind_Fails(PackageKind kind, int sessionCount)
    {
        var result = Package.Create(kind, "Abo", null, sessionCount, 60, 100m, "CHF", null, false, 0);

        Errors(result, "sessionCount").ShouldBe([PackageErrors.SessionCountInvalid]);
    }

    [Theory]
    [InlineData(PackageKind.Package, 2)]
    [InlineData(PackageKind.Package, 100)]
    public void Create_SessionCountAtBoundary_IsValid(PackageKind kind, int sessionCount) =>
        Package.Create(kind, "Abo", null, sessionCount, 60, 100m, "CHF", null, false, 0).IsSuccess.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(52)]
    [InlineData(255)]
    public void Create_InvalidSessionDuration_Fails(int minutes)
    {
        var result = Package.Create(PackageKind.Package, "Abo", null, 10, minutes, 100m, "CHF", null, false, 0);

        Errors(result, "sessionDurationMinutes").ShouldBe([PackageErrors.SessionDurationInvalid]);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(55)]
    [InlineData(240)]
    public void Create_SessionDuration_IsValid(int minutes) =>
        Package.Create(PackageKind.Package, "Abo", null, 10, minutes, 100m, "CHF", null, false, 0).IsSuccess.ShouldBeTrue();

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10.005")]
    [InlineData("1000000")]
    public void Create_InvalidPrice_Fails(string price)
    {
        var result = Package.Create(PackageKind.Package, "Abo", null, 10, 60, decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), "CHF", null, false, 0);

        Errors(result, "price").ShouldBe([PackageErrors.PriceInvalid]);
    }

    [Fact]
    public void Create_MaximumPrice_IsValid() =>
        Package.Create(PackageKind.Package, "Abo", null, 10, 60, Package.MaxPrice, "CHF", null, false, 0).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Create_InvalidFields_ReturnsAnErrorPerField()
    {
        var result = Package.Create(
            PackageKind.Package, " ", new string('x', 1001), 10, 60, 100m, "CHF", validityDays: 0, isAvailableOnline: false, sortOrder: -1);

        var errors = result.Error.ShouldBeOfType<ValidationError>().Errors;
        errors["name"].ShouldBe([PackageErrors.NameRequired]);
        errors["description"].ShouldBe([PackageErrors.DescriptionTooLong]);
        errors["validityDays"].ShouldBe([PackageErrors.ValidityDaysInvalid]);
        errors["sortOrder"].ShouldBe([PackageErrors.SortOrderInvalid]);
    }

    [Fact]
    public void Create_NameTooLong_Fails() =>
        Errors(Package.Create(PackageKind.Package, new string('x', 101), null, 10, 60, 100m, "CHF", null, false, 0), "name")
            .ShouldBe([PackageErrors.NameTooLong]);

    [Fact]
    public void Create_UndefinedKind_Fails() =>
        Errors(Package.Create((PackageKind)99, "Abo", null, 10, 60, 100m, "CHF", null, false, 0), "kind")
            .ShouldBe([PackageErrors.KindInvalid]);

    [Fact]
    public void Update_ValidInput_ChangesEverythingButTheKind()
    {
        var package = Create(PackageKind.Package);

        var result = package.Update("5er-Abo", "Five", 5, 45, 400m, "CHF", 90, isAvailableOnline: false, sortOrder: 7);

        result.IsSuccess.ShouldBeTrue();
        package.Kind.ShouldBe(PackageKind.Package);
        (package.Name, package.Description, package.SessionCount, package.SessionDurationMinutes, package.Price.Amount, package.ValidityDays, package.IsAvailableOnline, package.SortOrder)
            .ShouldBe(("5er-Abo", "Five", 5, 45, 400m, (int?)90, false, 7));
    }

    [Fact]
    public void Update_SingleSessionWithMoreSessions_FailsAndKeepsTheOldValues()
    {
        var package = Create(PackageKind.SingleSession, sessionCount: 1);

        var result = package.Update("Einzel", null, 2, 60, 100m, "CHF", null, true, 0);

        Errors(result, "sessionCount").ShouldBe([PackageErrors.SessionCountInvalid]);
        package.SessionCount.ShouldBe(1);
        package.Name.ShouldBe("Abo");
    }

    [Fact]
    public void DeactivateAndActivate_ToggleTheStatusAndRejectRepeats()
    {
        var package = Create(PackageKind.Package);

        package.Deactivate().IsSuccess.ShouldBeTrue();
        package.IsActive.ShouldBeFalse();
        package.Deactivate().Error.ShouldBe(PackageErrors.AlreadyInactive);

        package.Activate().IsSuccess.ShouldBeTrue();
        package.IsActive.ShouldBeTrue();
        package.Activate().Error.ShouldBe(PackageErrors.AlreadyActive);
    }

    private static Package Create(PackageKind kind, int sessionCount = 10, int? validityDays = 180, string? description = null) =>
        Package.Create(kind, "Abo", description, sessionCount, 60, 100m, "CHF", validityDays, true, 0).Value;

    private static string[] Errors(Result result, string field) =>
        result.Error.ShouldBeOfType<ValidationError>().Errors[field];
}
