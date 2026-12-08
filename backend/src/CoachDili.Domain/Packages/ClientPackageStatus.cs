namespace CoachDili.Domain.Packages;

/// <summary>Derived, never stored. Precedence: Cancelled, Exhausted, Expired, Active.</summary>
public enum ClientPackageStatus
{
    Active,
    Exhausted,
    Expired,
    Cancelled,
}
