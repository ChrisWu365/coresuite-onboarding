using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Export;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Everything a company has is exported or left out with a reason: a new table or column fails here (AC-51.9).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-51.9")]
public class DataExportCatalogueTests(ApiFactory factory)
{
    private static readonly Dictionary<string, string> NoTables = new(StringComparer.Ordinal);

    [Fact]
    public async Task Every_table_and_column_of_hr_in_the_database_is_exported_or_left_out()
    {
        var problems = Problems(ExportCatalogue.Tables, NoTables, await DatabaseAsync("hr"));

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public async Task Every_table_and_column_of_identity_in_the_database_is_exported_or_left_out()
    {
        var problems = Problems(IdentityExportCatalogue.Tables, IdentityExportCatalogue.LeftOutTables, await DatabaseAsync("identity"));

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public async Task Every_schema_of_the_database_has_a_catalogue()
    {
        Assert.Empty(await UnknownSchemasAsync());

        await factory.OwnerExecuteAsync("CREATE SCHEMA invented; CREATE TABLE invented.things (id int)");
        try
        {
            Assert.Equal(["invented"], await UnknownSchemasAsync());
        }
        finally
        {
            await factory.OwnerExecuteAsync("DROP SCHEMA invented CASCADE");
        }
    }

    // Every table outside the system's schemas, but the list of migrations, is in a schema a catalogue answers for.
    private async Task<List<string>> UnknownSchemasAsync()
    {
        _ = factory.Services;
        var schemas = await factory.OwnerStringsAsync(
            "SELECT DISTINCT table_schema FROM information_schema.tables WHERE table_schema <> 'information_schema' "
            + "AND table_schema NOT LIKE 'pg\\_%' AND table_name <> '__EFMigrationsHistory'");
        return [.. schemas.Except(["hr", "identity"]).Order(StringComparer.Ordinal)];
    }

    [Fact]
    public async Task An_unknown_table_or_column_is_reported()
    {
        var actual = await DatabaseAsync("hr");
        actual.Add(("sites", "invented_column"));
        actual.Add(("invented_table", "id"));

        var problems = Problems(ExportCatalogue.Tables, NoTables, actual);

        Assert.Equal(["invented_table: no decision", "sites.invented_column: no decision"], problems);
    }

    [Fact]
    public void Every_table_and_column_of_both_models_is_decided()
    {
        using var scope = factory.Services.CreateScope();
        var hr = Model(scope.TenantDb());
        var identity = Model(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());

        Assert.Empty(Problems(ExportCatalogue.Tables, NoTables, hr));
        Assert.Empty(Problems(IdentityExportCatalogue.Tables, IdentityExportCatalogue.LeftOutTables, identity));
    }

    [Fact]
    public async Task Every_document_type_and_every_kind_of_history_entry_is_decided()
    {
        var types = await factory.OwnerStringsAsync("SELECT id::text FROM hr.document_types");

        Assert.Equal(types.Select(short.Parse).Order(), ExportCatalogue.DocumentKinds.Keys.Order());
        Assert.Equal(Enum.GetValues<AuditAction>().Order(), IdentityExportCatalogue.History.Keys.Order());
    }

    private async Task<List<(string Table, string Column)>> DatabaseAsync(string schema)
    {
        _ = factory.Services;
        var columns = await factory.OwnerStringsAsync(
            $"SELECT table_name || ' ' || column_name FROM information_schema.columns WHERE table_schema = '{schema}'");
        return [.. columns.Select(column => column.Split(' ')).Select(parts => (parts[0], parts[1]))];
    }

    // xmin is a system column: the database lists it in no table.
    private static List<(string Table, string Column)> Model(DbContext db) =>
    [
        .. db.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()
            .Select(property => (entity.GetTableName()!, property.GetColumnName())))
            .Where(column => column.Item2 != "xmin"),
    ];

    private static List<string> Problems(
        IReadOnlyList<ExportTableSpec> specs, IReadOnlyDictionary<string, string> leftOutTables, List<(string Table, string Column)> actual)
    {
        var problems = new List<string>();
        foreach (var table in actual.GroupBy(column => column.Table))
        {
            var spec = specs.Where(candidate => candidate.DbTable == table.Key).ToList();
            if (spec.Count == 0)
            {
                if (!leftOutTables.ContainsKey(table.Key) && table.Key != "__EFMigrationsHistory")
                {
                    problems.Add($"{table.Key}: no decision");
                }

                continue;
            }

            var decided = spec.SelectMany(one => one.Columns.Concat(one.LeftOut.Keys)).Append("tenant_id").ToHashSet();
            problems.AddRange(table.Where(column => !decided.Contains(column.Column)).Select(column => $"{table.Key}.{column.Column}: no decision"));
        }

        return [.. problems.Distinct().Order(StringComparer.Ordinal)];
    }
}
