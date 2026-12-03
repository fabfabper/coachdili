using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoachDili.Infrastructure.Persistence;

internal static class DbContextOptionsBuilderExtensions
{
    public static DbContextOptionsBuilder UseCoachDiliNpgsql(this DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(WithoutGssEncryption(connectionString), npgsql => npgsql.MigrationsHistoryTable(Schemas.MigrationsHistoryTable, Schemas.App))
            .UseSnakeCaseNamingConvention();

    // Npgsql tries GSSAPI (Kerberos) encryption by default and logs an error when libgssapi_krb5 is missing,
    // as in the chiseled runtime image. We never use Kerberos.
    private static string WithoutGssEncryption(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { GssEncryptionMode = GssEncryptionMode.Disable }.ConnectionString;
}
