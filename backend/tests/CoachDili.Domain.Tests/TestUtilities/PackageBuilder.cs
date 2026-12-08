using CoachDili.Domain.Packages;

namespace CoachDili.Domain.Tests.TestUtilities;

internal sealed class PackageBuilder
{
    private PackageKind _kind = PackageKind.Package;
    private int _sessionCount = 10;
    private int _durationMinutes = 60;
    private int? _validityDays = 180;
    private bool _inactive;
    private bool _online = true;

    public PackageBuilder SingleSession()
    {
        _kind = PackageKind.SingleSession;
        _sessionCount = 1;
        return this;
    }

    public PackageBuilder WithSessions(int count)
    {
        _sessionCount = count;
        return this;
    }

    public PackageBuilder WithDuration(int minutes)
    {
        _durationMinutes = minutes;
        return this;
    }

    public PackageBuilder WithValidityDays(int? days)
    {
        _validityDays = days;
        return this;
    }

    public PackageBuilder OnlyForTrainerSale()
    {
        _online = false;
        return this;
    }

    public PackageBuilder Inactive()
    {
        _inactive = true;
        return this;
    }

    public Package Build()
    {
        var package = Package.Create(_kind, "10er-Abo", null, _sessionCount, _durationMinutes, 1000m, "CHF", _validityDays, _online, 0).Value;
        if (_inactive)
        {
            package.Deactivate();
        }

        return package;
    }
}
