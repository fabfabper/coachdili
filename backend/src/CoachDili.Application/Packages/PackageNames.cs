using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Packages;

internal static class PackageNames
{
    /// <summary>Whether another <b>active</b> product already uses <paramref name="name"/> (case-insensitive).</summary>
    public static Task<bool> IsUsedByOtherActivePackageAsync(
        this DbSet<Package> packages,
        string name,
        PackageId self,
        CancellationToken cancellationToken)
    {
        // EF translates ToLower() to SQL lower(); the .NET culture is irrelevant there.
#pragma warning disable CA1304, CA1311, CA1862
        var lower = name.ToLowerInvariant();
        return packages.AnyAsync(p => p.IsActive && p.Id != self && p.Name.ToLower() == lower, cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862
    }
}
