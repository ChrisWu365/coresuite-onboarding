using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The email worker handles each tenant separately (AC-29.28, AC-29.40).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantWorkerTests(ApiFactory factory)
{
    private static string Body(string marker) => marker + " {{Name}} {{Link}} {{ExpiresAt}}";

    [Fact]
    [Trait("AC", "AC-29.28")]
    public async Task Every_email_uses_its_own_tenants_template_and_a_failing_tenant_does_not_stop_the_others()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        await EmailTemplateKit.SaveOkAsync(a.Admin, EmailTemplateKey.HsNotification, "Subject A", Body("TEMPLATE-OF-A"));
        await EmailTemplateKit.SaveOkAsync(b.Admin, EmailTemplateKey.HsNotification, "Subject B", Body("TEMPLATE-OF-B"));
        try
        {
            var queuedA = await QueueLinkEmailAsync(a);
            var queuedB = await QueueLinkEmailAsync(b);

            await factory.DrainOutboxAsync();

            var mailA = Assert.Single(HsMails(queuedA.Email));
            var mailB = Assert.Single(HsMails(queuedB.Email));
            Assert.Contains("TEMPLATE-OF-A", mailA.Body, StringComparison.Ordinal);
            Assert.DoesNotContain("TEMPLATE-OF-B", mailA.Body, StringComparison.Ordinal);
            Assert.Contains("TEMPLATE-OF-B", mailB.Body, StringComparison.Ordinal);
            Assert.DoesNotContain("TEMPLATE-OF-A", mailB.Body, StringComparison.Ordinal);

            // B has lost a template: its turn fails and is skipped, A's email still goes out.
            var nextA = await QueueLinkEmailAsync(a);
            var nextB = await QueueLinkEmailAsync(b);
            using (TenantScopeKit.Working(b.TenantId))
            {
                await factory.QueryAsync(db => db.EmailTemplates.Where(row => row.Key == EmailTemplateKey.HsNotification).ExecuteDeleteAsync());
            }

            await factory.DrainOutboxAsync();
            Assert.Single(HsMails(nextA.Email));
            Assert.Empty(HsMails(nextB.Email));
            Assert.Equal(EmailOutboxStatus.Pending, (await JobOfAsync(b, nextB.Id)).Status);

            // The next start adds the template back; the next tick sends B's email.
            await factory.Services.InitializeHrModuleAsync();
            await factory.DrainOutboxAsync();
            Assert.Equal(EmailOutboxStatus.Sent, (await JobOfAsync(b, nextB.Id)).Status);
        }
        finally
        {
            await factory.Services.InitializeHrModuleAsync();
            await EmailTemplateKit.ResetAsync(a.Admin, EmailTemplateKey.HsNotification);
            await EmailTemplateKit.ResetAsync(b.Admin, EmailTemplateKey.HsNotification);
        }
    }

    [Fact]
    [Trait("AC", "AC-29.40")]
    public async Task A_tenant_with_a_long_queue_takes_at_most_100_jobs_before_the_next_tenant_has_its_turn()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var marker = $"fairness-{Guid.NewGuid():N}";
        try
        {
            await AddIneligibleEmployeesWithDueJobsAsync(a.TenantId, a.EmployeeId, 130, marker);
            await AddIneligibleEmployeesWithDueJobsAsync(b.TenantId, b.EmployeeId, 1, marker);

            var handled = await factory.Services.GetRequiredService<EmailOutboxTurns>().RunAsync(DateTimeOffset.UtcNow, CancellationToken.None);

            Assert.True(handled >= 131);
            // One transaction per turn, so the transaction id of a job names its turn, and ids only grow.
            var turns = await TurnsAsync(marker);
            var first = turns.Where(turn => turn.Tenant == a.TenantId).Min(turn => turn.Xid);
            Assert.Equal(100, turns.Count(turn => turn.Tenant == a.TenantId && turn.Xid == first));
            var turnOfB = Assert.Single(turns, turn => turn.Tenant == b.TenantId).Xid;
            Assert.True(turnOfB > first, "B's job was handled before A's first turn.");
            Assert.Contains(turns, turn => turn.Tenant == a.TenantId && turn.Xid > turnOfB);
        }
        finally
        {
            await RemoveCopiesAsync(marker);
        }
    }

    // Activation also sends its own emails to the same address; the saved templates are told apart by their subjects.
    private IEnumerable<SentEmail> HsMails(string email) =>
        factory.SentTo(email).Where(mail => mail.Subject.StartsWith("Subject ", StringComparison.Ordinal));

    private async Task<EmployeeResponseWithJob> QueueLinkEmailAsync(TenantData tenant)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        var employee = await factory.NewEmployeeAsync(tenant.Admin);
        using var queued = await tenant.Admin.PostAsync(OutboxKit.EmailUrl(employee.Id), null);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, queued.StatusCode);
        var job = await factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().Where(row => row.EmployeeId == employee.Id && row.Status == EmailOutboxStatus.Pending).SingleAsync());
        return new EmployeeResponseWithJob(job.Id, employee.Email);
    }

    private Task<EmailOutboxItem> JobOfAsync(TenantData tenant, Guid id)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(row => row.Id == id));
    }

    // Copies of a real employee that have left (no email to decrypt, so a job for one is failed by the sender's own check), each with a due job.
    private async Task AddIneligibleEmployeesWithDueJobsAsync(string tenantId, Guid templateEmployeeId, int count, string marker)
    {
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        // Foreign keys off for this transaction: the copies need no candidate rows (as in EmployeeSiteConstraintTests).
        await Run(connection, transaction, "SET LOCAL session_replication_role = replica", []);
        var columns = new List<string>();
        await using (var list = new NpgsqlCommand("SELECT column_name FROM information_schema.columns WHERE table_schema = 'hr' AND table_name = 'employees' ORDER BY ordinal_position", connection, transaction))
        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(0));
            }
        }

        var overrides = new Dictionary<string, string>
        {
            ["id"] = "gen_random_uuid()",
            ["candidate_id"] = "gen_random_uuid()",
            ["email_fingerprint"] = "NULL",
            ["previous_employee_id"] = "NULL",
            ["lifecycle_status"] = "'Inactive'",
            ["position_title"] = "@marker",
        };
        var select = string.Join(", ", columns.Select(column => overrides.GetValueOrDefault(column, $"e.{column}")));
        await Run(
            connection, transaction,
            $"INSERT INTO hr.employees ({string.Join(", ", columns)}) SELECT {select} FROM hr.employees e, generate_series(1, @count) WHERE e.id = @id AND e.tenant_id = @tenant",
            [("marker", marker), ("count", count), ("id", templateEmployeeId), ("tenant", tenantId)]);
        await Run(
            connection, transaction,
            """
            INSERT INTO hr.email_outbox (id, tenant_id, kind, employee_id, status, attempts, next_attempt_at, created_at)
            SELECT gen_random_uuid(), tenant_id, 'HsLink', id, 'Pending', 0, now() - interval '1 hour', now() - interval '1 hour'
            FROM hr.employees WHERE tenant_id = @tenant AND position_title = @marker
            """,
            [("tenant", tenantId), ("marker", marker)]);
        await transaction.CommitAsync();
    }

    // The copies cannot be read back (their encrypted fields are bound to the template's row id), so they must not outlive the test.
    private async Task RemoveCopiesAsync(string marker)
    {
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await Run(connection, transaction, "DELETE FROM hr.email_outbox WHERE employee_id IN (SELECT id FROM hr.employees WHERE position_title = @marker)", [("marker", marker)]);
        await Run(connection, transaction, "DELETE FROM hr.employees WHERE position_title = @marker", [("marker", marker)]);
        await transaction.CommitAsync();
    }

    private async Task<List<(string Tenant, long Xid)>> TurnsAsync(string marker)
    {
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT o.tenant_id, o.xmin::text::bigint FROM hr.email_outbox o JOIN hr.employees e ON e.id = o.employee_id WHERE e.position_title = @marker", connection);
        command.Parameters.AddWithValue("marker", marker);
        await using var reader = await command.ExecuteReaderAsync();
        var turns = new List<(string, long)>();
        while (await reader.ReadAsync())
        {
            turns.Add((reader.GetString(0), reader.GetInt64(1)));
        }

        return turns;
    }

    private static async Task Run(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }

    private sealed record EmployeeResponseWithJob(Guid Id, string Email);
}
