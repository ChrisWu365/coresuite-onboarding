using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr;

/// <summary>
/// Fills <c>email_fingerprint</c> for rows written before the column existed. Runs at startup right after the
/// migrations and does nothing once every row has one. It reads the raw ciphertext and updates only the fingerprint
/// column, so entities, audit stamps (<c>updated_at</c>) and the encryption interceptor are not involved. After this,
/// the entities keep the column current on every save. One tenant at a time (the context's): the statements name it, and a
/// clash is a clash between employees of that tenant only.
/// </summary>
internal static class EmailFingerprintBackfill
{
    private const int BatchSize = 200;

    public static async Task RunAsync(HrDbContext db, IFieldProtector protector, CancellationToken ct)
    {
        await FillCandidatesAsync(db, protector, ct);
        await FillEmployeesAsync(db, protector, ct);
    }

    private static async Task FillCandidatesAsync(HrDbContext db, IFieldProtector protector, CancellationToken ct)
    {
        var tenantId = db.RequiredTenantId();
        var field = Candidate.ProtectedFields.Single(candidate => candidate.Column == "email");
        var lastId = Guid.Empty;
        while (true)
        {
            var batch = await db.Database.SqlQuery<Stored>(
                $"""SELECT id AS "Id", email AS "Ciphertext" FROM hr.candidates WHERE tenant_id = {tenantId} AND email_fingerprint IS NULL AND id > {lastId} ORDER BY id LIMIT {BatchSize}""")
                .ToListAsync(ct);
            if (batch.Count == 0)
            {
                return;
            }

            foreach (var row in batch)
            {
                var fingerprint = protector.FingerprintOf(protector.Unprotect(row.Ciphertext, field.Context(CandidateConfiguration.Table, row.Id)));
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE hr.candidates SET email_fingerprint = {fingerprint} WHERE tenant_id = {tenantId} AND id = {row.Id} AND email_fingerprint IS NULL", ct);
            }

            lastId = batch[^1].Id;
        }
    }

    private static async Task FillEmployeesAsync(HrDbContext db, IFieldProtector protector, CancellationToken ct)
    {
        var tenantId = db.RequiredTenantId();
        var field = Employee.ProtectedFields.Single(employee => employee.Column == "email");
        var clashing = new SortedSet<Guid>();
        var lastId = Guid.Empty;
        while (true)
        {
            var batch = await db.Database.SqlQuery<Stored>(
                $"""SELECT id AS "Id", email AS "Ciphertext" FROM hr.employees WHERE tenant_id = {tenantId} AND email_fingerprint IS NULL AND id > {lastId} ORDER BY id LIMIT {BatchSize}""")
                .ToListAsync(ct);
            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                var fingerprint = protector.FingerprintOf(protector.Unprotect(row.Ciphertext, field.Context(EmployeeConfiguration.Table, row.Id)));
                try
                {
                    await db.Database.ExecuteSqlAsync(
                        $"UPDATE hr.employees SET email_fingerprint = {fingerprint} WHERE tenant_id = {tenantId} AND id = {row.Id} AND email_fingerprint IS NULL", ct);
                }
                catch (PostgresException exception) when (IsEmailClash(exception))
                {
                    await CollectClashAsync(db, row.Id, fingerprint, clashing, ct);
                }
            }

            lastId = batch[^1].Id;
        }

        if (clashing.Count > 0)
        {
            // Ids only: the message ends up in logs, and emails are personal information.
            throw new InvalidOperationException(
                "Employees share an email address, so the unique email index cannot be filled. Resolve these employees, then restart: "
                + string.Join(", ", clashing));
        }
    }

    private static bool IsEmailClash(Exception? exception) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: EmployeeConfiguration.UniqueEmailIndex };

    private static async Task CollectClashAsync(HrDbContext db, Guid id, string fingerprint, SortedSet<Guid> clashing, CancellationToken ct)
    {
        clashing.Add(id);
        var holders = await db.EmployedWithFingerprint(fingerprint).Select(employee => employee.Id).ToListAsync(ct);
        clashing.UnionWith(holders);
    }

    private sealed record Stored(Guid Id, string Ciphertext);
}
