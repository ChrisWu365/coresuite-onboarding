using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Identity.Export;
using Microsoft.EntityFrameworkCore;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The two database functions that delete a company that is due, called as the application role (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionEraseTests(ApiFactory factory)
{
    private static readonly string[] KeptTables = ["hr.deleted_files", "identity.tenant_deletions"];

    [Fact]
    [Trait("AC", "AC-60.10")]
    [Trait("AC", "AC-60.12")]
    public async Task A_due_company_goes_completely_and_the_other_is_exactly_as_before()
    {
        var doomed = await factory.NewFullCompanyAsync();
        var other = await factory.NewFullCompanyAsync();
        await factory.MemberOfAsync(doomed.Id, other.Id);
        var tables = await factory.TenantTablesAsync();
        var empty = new List<string>();
        foreach (var table in tables.Except(KeptTables))
        {
            if (await factory.CountAsync(table, $"tenant_id = '{doomed.Id}'") == 0)
            {
                empty.Add(table);
            }
        }

        Assert.Empty(empty);
        var keys = await factory.StorageKeysAsync(doomed.Id);
        var before = await factory.SnapshotAsync(other.Id);
        await factory.RequestAsync(doomed.Id);

        var erasure = await factory.EraseAsync(doomed.Id);

        foreach (var table in tables.Except(KeptTables))
        {
            Assert.Equal((table, 0L), (table, await factory.CountAsync(table, $"tenant_id = '{doomed.Id}'")));
        }

        Assert.Equal(0, await factory.CountAsync("identity.tenants", $"id = '{doomed.Id}'"));
        Assert.Equal(keys.Count, erasure.FileCount);
        Assert.Equal(before, await factory.SnapshotAsync(other.Id));

        await using var scope = factory.Services.CreateAsyncScope();
        var eraser = scope.ServiceProvider.GetRequiredService<ITenantDataEraser>();
        Assert.Equal(keys.Count, await eraser.CountFilesAsync(doomed.Id, default));
        await eraser.DeleteFilesAsync(doomed.Id, default);
        Assert.Equal(0, await eraser.CountFilesAsync(doomed.Id, default));
        foreach (var key in keys)
        {
            Assert.Null(await factory.FileHashAsync(key));
        }

        Assert.Equal(before, await factory.SnapshotAsync(other.Id));
    }

    [Fact]
    [Trait("AC", "AC-60.16")]
    public async Task The_functions_report_every_table_the_export_and_the_model_know()
    {
        var company = await factory.NewExportCompanyAsync();
        await factory.RequestAsync(company.TenantId);

        var erasure = await factory.EraseAsync(company.TenantId);

        var expected = (await factory.TenantTablesAsync()).Except(KeptTables)
            .Union(ExportCatalogue.Tables.Where(table => table.DbTable != "document_types").Select(table => "hr." + table.DbTable))
            .Union(["identity.tenants", "identity.AspNetUsers"])
            .Order(StringComparer.Ordinal);
        Assert.Equal(expected, erasure.RowCounts.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["deleted_files"], ExportCatalogue.LeftOutTables.Keys);
        Assert.Contains("tenant_deletions", IdentityExportCatalogue.LeftOutTables.Keys);
    }

    // Every text column whose name could be that of a stored file, with the decision. The deletion finds files through
    // hr.documents only: a new column must be added there, or listed here as naming no stored file.
    private static readonly string[] ColumnsThatLookLikeFiles =
    [
        "hr.deleted_files.storage_key: a stored file; what is left to remove after the rows are gone",
        "hr.documents.original_file_name: no file of its own, the name the uploaded file had",
        "hr.documents.storage_key: a stored file; copied to hr.deleted_files by the deletion",
        "hr.email_templates.key: no file, which email the template is for",
        "identity.AspNetUserLogins.ProviderKey: no file, the person's id at a sign-in provider",
        "identity.OpenIddictApplications.JsonWebKeySet: no file, the public keys of a sign-in client",
        "identity.tenant_roles.system_key: no file, which system role it is",
    ];

    [Fact]
    [Trait("AC", "AC-60.16")]
    public async Task Every_column_that_could_name_a_stored_file_has_a_decision()
    {
        _ = factory.Services;
        var columns = await factory.OwnerStringsAsync(
            "SELECT table_schema || '.' || table_name || '.' || column_name FROM information_schema.columns "
            + "WHERE table_schema IN ('hr', 'identity') AND data_type IN ('text', 'character varying', 'character', 'ARRAY') "
            + "AND lower(column_name) ~ '(storage|key|file|path|blob|url)' ORDER BY 1");

        Assert.Equal(
            ColumnsThatLookLikeFiles.Select(entry => entry.Split(':')[0]).Order(StringComparer.Ordinal), columns.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-60.11")]
    public async Task An_error_in_the_second_function_leaves_every_row_of_the_first()
    {
        var company = await factory.NewFullCompanyAsync();
        await factory.RequestAsync(company.Id);
        var before = await factory.SnapshotAsync(company.Id);
        using (await factory.RefusingDeleteOfAsync(company.Id))
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => factory.EraseAsync(company.Id));
            Assert.Equal("refused by the test", failure.MessageText);
        }

        Assert.Equal(before, await factory.SnapshotAsync(company.Id));
    }
}
