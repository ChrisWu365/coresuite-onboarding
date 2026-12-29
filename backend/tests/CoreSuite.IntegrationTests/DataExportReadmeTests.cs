using System.Text;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Identity.Export;

namespace CoreSuite.IntegrationTests;

/// <summary>The description in the ZIP names everything that is left out, with its reason (AC-51.8).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-51.8")]
public class DataExportReadmeTests(ApiFactory factory)
{
    [Fact]
    public async Task Every_left_out_table_column_and_kind_of_history_is_named_with_its_reason()
    {
        var export = await factory.ExportAsync(await factory.NewExportCompanyAsync());
        var readme = Encoding.UTF8.GetString(export["README.txt"]);
        var lines = readme.Split('\n');
        var missing = new List<string>();

        foreach (var (table, reason) in IdentityExportCatalogue.LeftOutTables)
        {
            if (!lines.Any(line => line.Contains(table, StringComparison.Ordinal) && line.Contains(reason, StringComparison.Ordinal)))
            {
                missing.Add($"table {table} ({reason})");
            }
        }

        foreach (var spec in ExportCatalogue.Tables.Concat(IdentityExportCatalogue.Tables))
        {
            missing.AddRange(spec.LeftOut.Where(column => !readme.Contains($"  left out: {column.Key} ({column.Value})", StringComparison.Ordinal))
                .Select(column => $"column {spec.Name}.{column.Key}"));
        }

        foreach (var (action, reason) in IdentityExportCatalogue.LeftOutHistory)
        {
            if (!lines.Any(line => line.Contains(action.ToString(), StringComparison.Ordinal) && line.Contains(reason, StringComparison.Ordinal)))
            {
                missing.Add($"history {action} ({reason})");
            }
        }

        Assert.Equal(
            IdentityExportCatalogue.History.Where(kind => kind.Value == HistoryTreatment.LeftOut).Select(kind => kind.Key).Order(),
            IdentityExportCatalogue.LeftOutHistory.Keys.Order());
        Assert.Empty(missing);
        foreach (var said in new[] { "without the name and the note", "leading blanks", "full-width", "reads as Prepared" })
        {
            Assert.Contains(said, readme, StringComparison.Ordinal);
        }

        foreach (var kind in IdentityExportCatalogue.History.Where(kind => kind.Value == HistoryTreatment.ExportedWithoutActor))
        {
            Assert.Contains(kind.Key.ToString(), readme, StringComparison.Ordinal);
        }
    }
}
