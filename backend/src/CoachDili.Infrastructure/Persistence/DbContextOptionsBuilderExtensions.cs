using Microsoft.EntityFrameworkCore;

namespace CoachDili.Infrastructure.Persistence;

internal static class DbContextOptionsBuilderExtensions
{
    public static DbContextOptionsBuilder UseCoachDiliNpgsql(this DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(Schemas.MigrationsHistoryTable, Schemas.App))
            .UseSnakeCaseNamingConvention();
}
