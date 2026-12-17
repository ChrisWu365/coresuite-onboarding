using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Raw-SQL helpers for the email worker tests: many due jobs in one tenant, and the turn (transaction) each was handled in.</summary>
internal static class TenantWorkerKit
{
    // Copies of a real employee that have left (no email to decrypt, so a job for one is failed by the sender's own check), each with a due job.
    internal static async Task AddIneligibleEmployeesWithDueJobsAsync(this ApiFactory factory, string tenantId, Guid templateEmployeeId, int count, string marker)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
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
    internal static async Task RemoveCopiesAsync(this ApiFactory factory, string marker)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await Run(connection, transaction, "DELETE FROM hr.email_outbox WHERE employee_id IN (SELECT id FROM hr.employees WHERE position_title = @marker)", [("marker", marker)]);
        await Run(connection, transaction, "DELETE FROM hr.employees WHERE position_title = @marker", [("marker", marker)]);
        await transaction.CommitAsync();
    }

    internal static async Task<List<(string Tenant, long Xid)>> TurnsAsync(this ApiFactory factory, string marker)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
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
}
