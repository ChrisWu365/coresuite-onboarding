namespace CoreSuite.UnitTests;

/// <summary>The start-up code that the rules of tenant isolation name (Slice 30).</summary>
internal static partial class TenantSourceRules
{
    /// <summary>
    /// The only source that may build its SQL by hand (<c>NpgsqlCommand</c>): the start-up that creates the application's role and grants it
    /// the tables (Slice 30). It touches no tenant row. The tenant setting of a connection is made by <c>TenantConnectionInterceptor</c> through
    /// <c>CreateCommand</c>, which the rules never forbade.
    /// </summary>
    public static readonly string[] StartupSqlFiles = ["CoreSuite.SharedKernel/Database/DatabaseRoleSetup.cs"];

    /// <summary>
    /// The only source that may read <c>ConnectionStrings:Owner</c> (the owner of the tables, whose rights ignore row-level security): the
    /// start-up. Everything the running application does uses <c>ConnectionStrings:Default</c>, the restricted role.
    /// </summary>
    public static readonly string[] OwnerSettingFiles =
    [
        "CoreSuite.SharedKernel/Database/DatabaseSettings.cs",
        "CoreSuite.SharedKernel/Database/DatabaseRoleSetup.cs",
        "Modules/CoreSuite.Modules.Hr/DependencyInjection.cs",
        "Modules/CoreSuite.Modules.Identity/DependencyInjection.cs",
        // The step after a restore, before the first request (slice 60).
        "Modules/CoreSuite.Modules.Identity/Platform/Deletion/RestoredDatabase.cs",
    ];

    private static readonly string[] OwnerSettingWords = ["ConnectionStrings:Owner", "GetConnectionString(\"Owner\")", "OwnerConnection"];

    /// <summary>The ways <paramref name="source"/> reaches the owner's connection string.</summary>
    public static IEnumerable<string> OwnerSettingUses(string source) => OwnerSettingWords.Where(word => source.Contains(word, StringComparison.Ordinal));
}
