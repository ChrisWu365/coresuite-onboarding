using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.TenantMigrationKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The hr migration of slice 39: every business row moves to the default tenant and the database itself keeps tenants apart.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDataMigrationTests(ApiFactory factory)
{
    private const string LastMigrationBefore = "Slice27AssignmentDates";

    private string ApiConnection => factory.OwnerConnectionString;

    [Fact]
    [Trait("AC", "AC-29.1")]
    [Trait("AC", "AC-29.6")]
    public async Task Migrating_rows_of_all_19_tables_gives_them_the_default_tenant_and_changes_nothing_else()
    {
        await using var scratch = await ScratchDatabase.CreateAsync(ApiConnection);
        await using var db = scratch.NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(LastMigrationBefore);
        await using var connection = await scratch.OpenAsync();
        foreach (var table in Tables)
        {
            await InsertRowAsync(connection, table);
        }

        await LinkRowsAsync(connection);
        var before = new Dictionary<string, string[]>();
        foreach (var table in Tables.Append("document_types"))
        {
            before[table] = await ReadRowsAsync(connection, table);
            Assert.NotEmpty(before[table]);
        }

        await migrator.MigrateAsync();

        foreach (var (table, rows) in before)
        {
            Assert.Equal(rows, await ReadRowsAsync(connection, table));
            if (table != "document_types")
            {
                Assert.Equal(0L, await ScalarAsync(connection, $"SELECT count(*) FROM hr.{table} WHERE tenant_id IS DISTINCT FROM '{DefaultTenant.Id}'"));
            }
        }

        // The comparison above leaves the closing columns of slice 49 out: an upgraded candidate has nothing in them.
        Assert.Equal(0L, await ScalarAsync(connection,
            "SELECT count(*) FROM hr.candidates WHERE num_nonnulls(closing_outcome, withdrew_on, withdrew_by, unmet_condition) > 0"));
        // The same for the encrypted columns of slice 63: a schema change fills nothing (the start-up does, with the key).
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM hr.candidates WHERE review_note_encrypted IS NOT NULL"));
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM hr.audit_logs WHERE reason_encrypted IS NOT NULL"));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        // The upgraded database is the one a new installation gets, and the model matches the snapshot.
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(await SchemaOfAsync(ApiConnection), await SchemaOfAsync(scratch.ConnectionString));
    }

    [Fact]
    [Trait("AC", "AC-29.2")]
    public async Task Every_business_table_has_a_tenant_column_that_is_required_and_has_no_default()
    {
        // Starting the host migrates the database; without it this test depends on another one having run first.
        _ = factory.Services;
        await using var connection = new NpgsqlConnection(ApiConnection);
        await connection.OpenAsync();
        var tables = await StringsAsync(connection, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'hr' AND table_type = 'BASE TABLE'");
        // The only tables without the column: the shared lookup and EF's own history.
        var shared = new[] { "document_types", "__EFMigrationsHistory" };
        var tenantOwned = tables.Except(shared).Order().ToArray();
        Assert.Equal(21, tenantOwned.Length);
        var columns = await StringsAsync(connection,
            "SELECT table_name || ' ' || data_type || '(' || character_maximum_length || ') ' || is_nullable || ' ' || coalesce(column_default, '-') "
            + "FROM information_schema.columns WHERE table_schema = 'hr' AND column_name = 'tenant_id'");
        Assert.Equal(tenantOwned.Select(table => $"{table} character varying(64) NO -").Order(), columns.Order());

        var exception = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var command = new NpgsqlCommand("INSERT INTO hr.sites (id, name, is_active, created_at, updated_at) VALUES (gen_random_uuid(), 'No tenant', true, now(), now())", connection);
            await command.ExecuteNonQueryAsync();
        });
        Assert.Equal(PostgresErrorCodes.NotNullViolation, exception.SqlState);
    }

    [Fact]
    [Trait("AC", "AC-29.36")]
    public async Task Every_foreign_key_between_two_tenant_tables_includes_the_tenant()
    {
        await using var connection = new NpgsqlConnection(ApiConnection);
        await connection.OpenAsync();
        var keys = await StringsAsync(connection, """
            SELECT c.conname || ' ' || (SELECT string_agg(a.attname, ',' ORDER BY k.ord) FROM unnest(c.conkey) WITH ORDINALITY k(attnum, ord) JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = k.attnum)
                   || ' -> ' || (SELECT string_agg(a.attname, ',' ORDER BY k.ord) FROM unnest(c.confkey) WITH ORDINALITY k(attnum, ord) JOIN pg_attribute a ON a.attrelid = c.confrelid AND a.attnum = k.attnum)
            FROM pg_constraint c
            WHERE c.contype = 'f' AND c.connamespace = 'hr'::regnamespace
              AND EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = c.conrelid AND attname = 'tenant_id')
              AND EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = c.confrelid AND attname = 'tenant_id')
            """);

        Assert.Equal(31, keys.Count);
        Assert.All(keys, key => Assert.Matches(@" tenant_id,\w+ -> tenant_id,id$", key));
    }

    [Fact]
    [Trait("AC", "AC-29.18")]
    public async Task The_four_names_are_unique_per_tenant_and_token_hashes_and_storage_keys_across_the_installation()
    {
        await using var connection = new NpgsqlConnection(ApiConnection);
        await connection.OpenAsync();
        var definitions = await StringsAsync(connection, "SELECT indexname || ' ' || indexdef FROM pg_indexes WHERE schemaname = 'hr'");

        string Definition(string name) => Assert.Single(definitions, line => line.StartsWith(name + " ", StringComparison.Ordinal));
        Assert.Contains("(tenant_id, lower((name)::text))", Definition("ix_sites_name_lower"), StringComparison.Ordinal);
        Assert.Contains("(tenant_id, lower((title)::text))", Definition("ix_contract_templates_title_lower"), StringComparison.Ordinal);
        Assert.Contains("(tenant_id, key)", Definition("ux_email_templates_key"), StringComparison.Ordinal);
        Assert.Contains("(tenant_id, email_fingerprint)", Definition("ux_employees_email_fingerprint"), StringComparison.Ordinal);
        Assert.DoesNotContain("tenant_id", Definition("ix_candidates_token_hash"), StringComparison.Ordinal);
        Assert.DoesNotContain("tenant_id", Definition("ux_hs_links_token_hash"), StringComparison.Ordinal);
        Assert.DoesNotContain("tenant_id", Definition("IX_documents_storage_key"), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-29.6")]
    public async Task Starting_the_application_gives_the_default_tenant_every_email_template()
    {
        await factory.Services.InitializeHrModuleAsync();
        await using var connection = new NpgsqlConnection(ApiConnection);
        await connection.OpenAsync();

        Assert.Equal((long)Enum.GetValues<EmailTemplateKey>().Length, await ScalarAsync(connection, $"SELECT count(*) FROM hr.email_templates WHERE tenant_id = '{DefaultTenant.Id}'"));
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM hr.email_templates WHERE tenant_id NOT IN (SELECT id FROM identity.tenants)"));
    }
}
