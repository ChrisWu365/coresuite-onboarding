using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>What a connection of the application role may write: rows of its own tenant only (AC-30.2, AC-30.5).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RowSecurityWriteTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-30.2")]
    public async Task An_insert_for_another_tenant_fails_and_an_update_or_delete_of_its_rows_affects_none()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        await using var owner = await factory.OpenOwnerAsync();
        await using var app = await factory.OpenAppAsync(a.TenantId);
        var name = $"Rls {Guid.NewGuid():N}";

        // The same statement succeeds for the tenant on the connection, so the refusal below is the policy and not a bad statement.
        Assert.Equal(1, await RowSecurityKit.ExecuteAsync(app, RowSecurityKit.InsertSite, ("name", name), ("tenant", a.TenantId)));
        var mine = await RowSecurityKit.RefusedAsync(app, RowSecurityKit.InsertSite, ("name", $"{name} b"), ("tenant", b.TenantId));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, mine.SqlState);
        // A row of its own cannot be handed to another tenant by an update either.
        var moved = await RowSecurityKit.RefusedAsync(app, "UPDATE hr.sites SET tenant_id = @b WHERE name = @name", ("b", b.TenantId), ("name", name));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, moved.SqlState);
        Assert.Equal(0, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM hr.sites WHERE name = @n AND tenant_id = @b", ("n", $"{name} b"), ("b", b.TenantId)));

        // Every tenant table: B's rows are neither changed nor deleted. In a transaction that is rolled back, so a failure destroys nothing.
        foreach (var table in await RowSecurityKit.TenantTablesAsync(owner))
        {
            await using var transaction = await app.BeginTransactionAsync();
            if (table == "sensitive_views")
            {
                // Append-only (slice 41): the application role may not change or delete an entry at all, so the right is refused before any row is looked at.
                var refused = await RowSecurityKit.RefusedAsync(app, $"UPDATE hr.{table} SET tenant_id = tenant_id WHERE tenant_id = @b", ("b", b.TenantId));
                await transaction.RollbackAsync();
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
                continue;
            }

            if (table == "deleted_files")
            {
                // The files still to be removed (slice 60): the application role only reads and deletes its own entries.
                var untouched = await RowSecurityKit.ExecuteAsync(app, $"DELETE FROM hr.{table} WHERE tenant_id = @b", ("b", b.TenantId));
                var refused = await RowSecurityKit.RefusedAsync(app, $"UPDATE hr.{table} SET tenant_id = tenant_id WHERE tenant_id = @b", ("b", b.TenantId));
                await transaction.RollbackAsync();
                Assert.Equal(0, untouched);
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
                continue;
            }

            if (table is "data_exports" or "audit_logs")
            {
                // Never deleted by the application role (exports slice 51, history slice 60): it may not delete any entry, its own included.
                var untouched = await RowSecurityKit.ExecuteAsync(app, $"UPDATE hr.{table} SET tenant_id = tenant_id WHERE tenant_id = @b", ("b", b.TenantId));
                var refused = await RowSecurityKit.RefusedAsync(app, $"DELETE FROM hr.{table} WHERE tenant_id = @b", ("b", b.TenantId));
                await transaction.RollbackAsync();
                Assert.Equal(0, untouched);
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
                continue;
            }

            var updated = await RowSecurityKit.ExecuteAsync(app, $"UPDATE hr.{table} SET tenant_id = tenant_id WHERE tenant_id = @b", ("b", b.TenantId));
            var deleted = await RowSecurityKit.ExecuteAsync(app, $"DELETE FROM hr.{table} WHERE tenant_id = @b", ("b", b.TenantId));
            await transaction.RollbackAsync();
            Assert.True(updated == 0 && deleted == 0, $"{table}: {updated} rows of another tenant updated, {deleted} deleted.");
        }

        await RowSecurityKit.ExecuteAsync(owner, "DELETE FROM hr.sites WHERE name = @n", ("n", name));
    }
}
