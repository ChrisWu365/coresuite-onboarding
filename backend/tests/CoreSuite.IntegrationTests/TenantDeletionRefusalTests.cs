using CoreSuite.SharedKernel;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>What the database refuses the application itself (slice 60, AC-60.17).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionRefusalTests(ApiFactory factory)
{
    private const string Held = "UPDATE identity.tenant_deletions SET held_at = now() WHERE tenant_id = '{0}'";
    private const string Cancelled = "UPDATE identity.tenant_deletions SET status = 'Cancelled', cancelled_at = now() WHERE tenant_id = '{0}'";
    private const string NotLeaving = "UPDATE identity.tenants SET status = 'Active', status_before_leaving = NULL WHERE id = '{0}'";

    private async Task<NpgsqlConnection> ApplicationAsync()
    {
        _ = factory.Services;
        var connection = new NpgsqlConnection(factory.AppConnectionString());
        await connection.OpenAsync();
        return connection;
    }

    private async Task AssertRefusedAsync(string? tenantId)
    {
        await using var application = await ApplicationAsync();
        foreach (var function in new[] { "hr.delete_due_tenant", "identity.delete_due_tenant" })
        {
            await using var command = new NpgsqlCommand($"SELECT * FROM {function}(@id)", application);
            command.Parameters.AddWithValue("id", NpgsqlTypes.NpgsqlDbType.Text, (object?)tenantId ?? DBNull.Value);
            var failure = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
            Assert.Equal("The company is not due for deletion.", failure.MessageText);
        }
    }

    [Theory]
    [InlineData(Held)]
    [InlineData(Cancelled)]
    [InlineData(NotLeaving)]
    [Trait("AC", "AC-60.17")]
    public async Task A_company_whose_request_does_not_count_is_refused(string change)
    {
        var company = await factory.NewExportCompanyAsync();
        await factory.RequestAsync(company.TenantId);
        await factory.OwnerExecuteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, change, company.TenantId));

        await AssertRefusedAsync(company.TenantId);

        Assert.Equal(1, await factory.CountAsync("identity.tenants", $"id = '{company.TenantId}'"));
    }

    [Fact]
    [Trait("AC", "AC-60.17")]
    public async Task No_request_an_unknown_id_no_id_another_company_and_the_first_company_are_refused()
    {
        var due = await factory.NewExportCompanyAsync();
        var other = await factory.NewExportCompanyAsync();
        await factory.RequestAsync(due.TenantId);
        await factory.RequestAsync(DefaultTenant.Id);
        try
        {
            foreach (var id in new[] { other.TenantId, Guid.NewGuid().ToString(), null, DefaultTenant.Id })
            {
                await AssertRefusedAsync(id);
            }
        }
        finally
        {
            await factory.OwnerExecuteAsync(
                $"DELETE FROM identity.tenant_deletions WHERE tenant_id = '{DefaultTenant.Id}';"
                + $"UPDATE identity.tenants SET status = status_before_leaving, status_before_leaving = NULL WHERE id = '{DefaultTenant.Id}'");
        }
    }

    [Fact]
    [Trait("AC", "AC-60.17")]
    public async Task One_second_before_the_ninety_days_is_too_early()
    {
        var company = await factory.NewExportCompanyAsync();
        await using var application = await ApplicationAsync();
        await using var transaction = await application.BeginTransactionAsync();
        // now() is the start of this transaction for everything in it.
        await using var clock = new NpgsqlCommand("SELECT now()::text", application, transaction);
        var now = (string)(await clock.ExecuteScalarAsync())!;
        await factory.RequestAsync(company.TenantId, $"'{now}'::timestamptz - interval '2160 hours' + interval '1 second'");
        await using var due = new NpgsqlCommand($"SELECT identity.tenant_deletion_due('{company.TenantId}')", application, transaction);

        Assert.False((bool)(await due.ExecuteScalarAsync())!);
        await factory.OwnerExecuteAsync($"DELETE FROM identity.tenant_deletions WHERE tenant_id = '{company.TenantId}'");
        await factory.RequestAsync(company.TenantId, $"'{now}'::timestamptz - interval '2160 hours'");
        Assert.True((bool)(await due.ExecuteScalarAsync())!);
    }

    [Theory]
    [InlineData("INSERT INTO identity.tenant_deletions (id, tenant_id, reason, requested_by, status) VALUES (gen_random_uuid(), 'x', 'TrialEnded', gen_random_uuid(), 'Completed')")]
    [InlineData("INSERT INTO identity.tenant_deletions (id, tenant_id, reason, requested_by, requested_at) VALUES (gen_random_uuid(), 'x', 'TrialEnded', gen_random_uuid(), now())")]
    [InlineData("INSERT INTO identity.tenant_deletions (id, tenant_id, reason, requested_by, held_at) VALUES (gen_random_uuid(), 'x', 'TrialEnded', gen_random_uuid(), now())")]
    [InlineData("UPDATE identity.tenant_deletions SET requested_at = now()")]
    [InlineData("UPDATE identity.tenant_deletions SET held_at = NULL")]
    [InlineData("DELETE FROM identity.tenant_deletions")]
    [InlineData("DELETE FROM identity.tenants")]
    [InlineData("DELETE FROM identity.\"AspNetUsers\"")]
    [InlineData("DELETE FROM identity.audit_logs")]
    [InlineData("DELETE FROM hr.audit_logs")]
    [InlineData("INSERT INTO hr.deleted_files (tenant_id, storage_key) VALUES ('x', 'y')")]
    [InlineData("UPDATE hr.deleted_files SET storage_key = 'y'")]
    [Trait("AC", "AC-60.17")]
    public async Task The_application_role_lacks_the_right(string statement)
    {
        await using var application = await ApplicationAsync();

        var failure = await Assert.ThrowsAsync<PostgresException>(() => RowSecurityKit.ExecuteAsync(application, statement));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, failure.SqlState);
    }

    [Theory]
    [InlineData("Cancelled", "Scheduled")]
    [InlineData("Completed", "Scheduled")]
    [InlineData("Completed", "DeletingFiles")]
    [InlineData("Scheduled", "Completed")]
    [InlineData("Scheduled", "DeletingFiles")]
    [Trait("AC", "AC-60.17")]
    public async Task The_application_role_cannot_move_a_request_past_its_states(string from, string to)
    {
        var id = Guid.NewGuid();
        await factory.OwnerExecuteAsync(
            "INSERT INTO identity.tenants (id, name, status, created_at, updated_at) VALUES "
            + $"('{id}', 'Trigger {id}', 'Active', now(), now());"
            + "INSERT INTO identity.tenant_deletions (id, tenant_id, reason, requested_by, status) VALUES "
            + $"('{id}', '{id}', 'TrialEnded', gen_random_uuid(), '{from}')");
        await using var application = await ApplicationAsync();

        var failure = await Assert.ThrowsAsync<PostgresException>(
            () => RowSecurityKit.ExecuteAsync(application, $"UPDATE identity.tenant_deletions SET status = '{to}' WHERE id = '{id}'"));

        Assert.Equal(PostgresErrorCodes.RaiseException, failure.SqlState);
        // A made-up proof would otherwise stay in the list the other tests read.
        await factory.OwnerExecuteAsync($"DELETE FROM identity.tenant_deletions WHERE id = '{id}'; DELETE FROM identity.tenants WHERE id = '{id}'");
    }

    [Fact]
    [Trait("AC", "AC-60.17")]
    public async Task Public_may_run_none_of_the_functions()
    {
        _ = factory.Services;

        var open = await factory.OwnerStringsAsync(
            "SELECT p.proname::text FROM pg_proc p, aclexplode(coalesce(p.proacl, acldefault('f', p.proowner))) a "
            + "WHERE a.grantee = 0 AND p.proname IN ('delete_due_tenant', 'tenant_deletion_due', 'guard_tenant_deletion')");

        Assert.Empty(open);
    }
}
