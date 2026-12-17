using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace CoreSuite.SharedKernel.Database;

/// <summary>
/// The two database connections (Slice 30). <c>ConnectionStrings:Default</c> is the restricted application role, for everything the
/// running application does. <c>ConnectionStrings:Owner</c> is the owner of the tables, whose rights ignore row-level security: only
/// start-up (migrations, the role and its grants, seeding) uses it, on connections that are closed again when the work is done.
/// A source scan (<c>TenantSourceRulesTests</c>) keeps every other file away from it.
/// </summary>
public static class DatabaseSettings
{
    public const string DefaultSetting = "ConnectionStrings:Default";

    public const string OwnerSetting = "ConnectionStrings:Owner";

    /// <summary>Names the start-up's connections in <c>pg_stat_activity</c>, so a test can prove none is left open.</summary>
    public const string StartupApplicationName = "coresuite-startup";

    /// <summary>The application connection's user and password, from <c>ConnectionStrings:Default</c>.</summary>
    internal static NpgsqlConnectionStringBuilder Application(IConfiguration configuration) => Read(configuration, DefaultSetting);

    /// <summary>
    /// The owner's connection string for start-up work: never pooled, so no connection stays open after it, and named for
    /// <see cref="StartupApplicationName"/>.
    /// </summary>
    public static string OwnerConnectionString(IConfiguration configuration)
    {
        var owner = Read(configuration, OwnerSetting);
        owner.Pooling = false;
        owner.ApplicationName = StartupApplicationName;
        return owner.ConnectionString;
    }

    /// <summary>Points a context that is about to run start-up work (before it opens a connection) at the owner.</summary>
    public static void UseOwnerConnection(this DbContext context, IConfiguration configuration) =>
        context.Database.SetConnectionString(OwnerConnectionString(configuration));

    private static NpgsqlConnectionStringBuilder Read(IConfiguration configuration, string setting)
    {
        var value = configuration[setting];
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{setting} (env {setting.Replace(":", "__", StringComparison.Ordinal)}) is not configured.");
        }

        try
        {
            return new NpgsqlConnectionStringBuilder(value);
        }
        catch (ArgumentException)
        {
            // Npgsql's message can quote the text it could not read, and that text may hold the password.
            throw new InvalidOperationException($"{setting} is not a valid PostgreSQL connection string.");
        }
    }
}
