using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>What the database shows a connection of the application role: only the rows of the tenant set on it (AC-30.1, AC-30.3, AC-30.4).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RowSecurityReadTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-30.1")]
    public async Task Raw_SQL_without_a_condition_reads_only_the_rows_of_the_tenant_on_the_connection_in_all_18_tables()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        await using var owner = await factory.OpenOwnerAsync();
        var tables = await RowSecurityKit.TenantTablesAsync(owner);
        Assert.Equal(18, tables.Count);

        var tablesWithRowsOfBoth = 0;
        foreach (var (mine, other) in new[] { (a.TenantId, b.TenantId), (b.TenantId, a.TenantId) })
        {
            await using var app = await factory.OpenAppAsync(mine);
            foreach (var table in tables)
            {
                var own = await RowSecurityKit.CountAsync(owner, $"SELECT count(*) FROM hr.{table} WHERE tenant_id = @t", ("t", mine));
                var foreign = await RowSecurityKit.CountAsync(owner, $"SELECT count(*) FROM hr.{table} WHERE tenant_id = @t", ("t", other));
                var seen = await RowSecurityKit.CountAsync(app, $"SELECT count(*) FROM hr.{table}");
                var seenOfOther = await RowSecurityKit.CountAsync(app, $"SELECT count(*) FROM hr.{table} WHERE tenant_id = @t", ("t", other));

                Assert.True(own == seen, $"{table}: tenant {mine} has {own} rows and sees {seen}.");
                Assert.True(seenOfOther == 0, $"{table}: tenant {mine} sees {seenOfOther} rows of {other} (which has {foreign}).");
                tablesWithRowsOfBoth += own > 0 && foreign > 0 ? 1 : 0;
            }
        }

        // The check proves something only where the other tenant has rows to leak.
        Assert.True(tablesWithRowsOfBoth >= 2 * 14, $"Only {tablesWithRowsOfBoth} table checks had rows of both tenants.");
    }

    [Theory]
    [Trait("AC", "AC-30.3")]
    [InlineData(null)]
    [InlineData("")]
    public async Task Without_a_tenant_every_tenant_table_reads_as_empty_and_refuses_inserts_and_an_empty_tenant_id_counts_as_none(string? set)
    {
        await factory.TwoTenantsAsync();
        await using var owner = await factory.OpenOwnerAsync();
        var tables = await RowSecurityKit.TenantTablesAsync(owner);
        await using var app = await factory.OpenAppAsync(set);

        var filled = 0;
        foreach (var table in tables)
        {
            filled += await RowSecurityKit.CountAsync(owner, $"SELECT count(*) FROM hr.{table}") > 0 ? 1 : 0;
            Assert.Equal(0, await RowSecurityKit.CountAsync(app, $"SELECT count(*) FROM hr.{table}"));
        }

        Assert.True(filled >= 14, $"Only {filled} tables hold rows, so the empty reads prove little.");
        var refused = await RowSecurityKit.RefusedAsync(app, RowSecurityKit.InsertSite, ("name", $"None {Guid.NewGuid():N}"), ("tenant", ""));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
        // An insert that names a real tenant is refused too: the connection has none.
        var named = await RowSecurityKit.RefusedAsync(app, RowSecurityKit.InsertSite, ("name", $"None {Guid.NewGuid():N}"), ("tenant", DefaultTenantId));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, named.SqlState);
    }

    private static string DefaultTenantId => CoreSuite.SharedKernel.DefaultTenant.Id;

    [Fact]
    [Trait("AC", "AC-30.4")]
    public async Task Every_table_of_hr_has_row_level_security_and_a_tenant_policy_unless_it_is_listed_as_shared()
    {
        await using var owner = await factory.OpenOwnerAsync();
        var all = await TenantMigrationKit.StringsAsync(owner, "SELECT relname FROM pg_class WHERE relnamespace = 'hr'::regnamespace AND relkind = 'r' ORDER BY 1");
        var secured = await TenantMigrationKit.StringsAsync(owner, """
            SELECT c.relname FROM pg_class c JOIN pg_policy p ON p.polrelid = c.oid
            WHERE c.relnamespace = 'hr'::regnamespace AND c.relrowsecurity
              AND pg_get_expr(p.polqual, p.polrelid) LIKE '%tenant_id%app.tenant_id%'
              AND pg_get_expr(p.polwithcheck, p.polrelid) LIKE '%tenant_id%app.tenant_id%'
            ORDER BY 1
            """);

        var unprotected = all.Except(secured).Except(RowSecurityKit.SharedTables).ToList();
        Assert.True(unprotected.Count == 0, $"Tables without row-level security and a tenant policy: {string.Join(", ", unprotected)}");
        // The shared list names real tables only, and a shared table is not silently secured.
        Assert.Equal(RowSecurityKit.SharedTables.Order(), all.Intersect(RowSecurityKit.SharedTables).Order());
        Assert.Empty(secured.Intersect(RowSecurityKit.SharedTables));
    }
}
