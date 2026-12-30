using System.Diagnostics;
using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Encryption;

/// <summary>
/// Encrypts the notes of rows written before slice 63 (<c>candidates.review_note</c> and the personal texts of
/// <c>audit_logs.reason</c>) and empties the plain columns. Runs at start-up, one company at a time (the context's), before any
/// request; it does nothing once no plain text is left, and also empties what older code wrote later. Raw SQL, so that audit
/// stamps (<c>updated_at</c>) and the history entries stay as they were. No text goes into a message or a log: ids only.
/// </summary>
internal static partial class NoteEncryption
{
    private const int BatchSize = 500;

    public static async Task RunAsync(HrDbContext db, IFieldProtector protector, ILogger logger, CancellationToken ct)
    {
        var tenantId = db.RequiredTenantId();
        var fixedActions = AuditReasons.Fixed.ToArray();
        var plainNotes = await db.Database.SqlQuery<bool>(
            $"""SELECT EXISTS (SELECT 1 FROM hr.candidates WHERE tenant_id = {tenantId} AND review_note IS NOT NULL) AS "Value" """)
            .SingleAsync(ct);
        var plainReasons = await db.Database.SqlQuery<bool>(
            $"""SELECT EXISTS (SELECT 1 FROM hr.audit_logs WHERE tenant_id = {tenantId} AND reason IS NOT NULL AND action <> ALL({fixedActions})) AS "Value" """)
            .SingleAsync(ct);
        if (!plainNotes && !plainReasons)
        {
            return;
        }

        await CheckKeyAsync(db, protector, ct);
        var watch = Stopwatch.StartNew();
        var noteField = Candidate.ProtectedFields.Single(field => field.Column == "review_note_encrypted");
        var notes = await ConvertAsync(
            db, protector, id => noteField.Context(CandidateConfiguration.Table, id),
            after => db.Database.SqlQuery<Stored>(
                $"""SELECT id AS "Id", review_note AS "Text" FROM hr.candidates WHERE tenant_id = {tenantId} AND review_note IS NOT NULL AND id > {after} ORDER BY id LIMIT {BatchSize} FOR UPDATE""")
                .ToListAsync(ct),
            (ids, values) => db.Database.ExecuteSqlAsync(
                $"UPDATE hr.candidates AS c SET review_note_encrypted = row.value, review_note = NULL FROM unnest({ids}, {values}) AS row(id, value) WHERE c.tenant_id = {tenantId} AND c.id = row.id",
                ct),
            ct);
        var reasonField = AuditLog.ProtectedFields[0];
        var reasons = await ConvertAsync(
            db, protector, id => reasonField.Context(AuditLogConfiguration.Table, id),
            after => db.Database.SqlQuery<Stored>(
                $"""SELECT id AS "Id", reason AS "Text" FROM hr.audit_logs WHERE tenant_id = {tenantId} AND reason IS NOT NULL AND action <> ALL({fixedActions}) AND id > {after} ORDER BY id LIMIT {BatchSize} FOR UPDATE""")
                .ToListAsync(ct),
            (ids, values) => db.Database.ExecuteSqlAsync(
                $"UPDATE hr.audit_logs AS a SET reason_encrypted = row.value, reason = NULL FROM unnest({ids}, {values}) AS row(id, value) WHERE a.tenant_id = {tenantId} AND a.id = row.id",
                ct),
            ct);
        Encrypted(logger, notes, reasons, tenantId, watch.ElapsedMilliseconds);
    }

    // A key that does not read the company's data would make notes that nobody can read, and the plain ones would be gone.
    // A company with no encrypted value has nothing to compare with.
    private static async Task CheckKeyAsync(HrDbContext db, IFieldProtector protector, CancellationToken ct)
    {
        var tenantId = db.RequiredTenantId();
        var table = CandidateConfiguration.Table;
        var field = Candidate.ProtectedFields.Single(candidate => candidate.Column == "email").Context;
        var sample = await db.Database.SqlQuery<Stored>(
            $"""SELECT id AS "Id", email AS "Text" FROM hr.candidates WHERE tenant_id = {tenantId} ORDER BY id LIMIT 1""").ToListAsync(ct);
        if (sample.Count == 0)
        {
            table = EmployeeConfiguration.Table;
            field = Employee.ProtectedFields.Single(employee => employee.Column == "email").Context;
            sample = await db.Database.SqlQuery<Stored>(
                $"""SELECT id AS "Id", email AS "Text" FROM hr.employees WHERE tenant_id = {tenantId} ORDER BY id LIMIT 1""").ToListAsync(ct);
        }

        try
        {
            _ = sample.Select(row => protector.Unprotect(row.Text, field(table, row.Id))).ToList();
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException(
                $"The key in App:DataEncryptionKey (env App__DataEncryptionKey) does not read the data of company {tenantId}. No note of this company was changed. "
                + "Start with the key that encrypted the data.", exception);
        }
    }

    // One transaction per batch: a stop loses at most the open one, and a done row no longer matches the read.
    private static async Task<int> ConvertAsync(
        HrDbContext db, IFieldProtector protector, Func<Guid, string> context, Func<Guid, Task<List<Stored>>> read,
        Func<Guid[], string[], Task<int>> write, CancellationToken ct)
    {
        var done = 0;
        var after = Guid.Empty;
        while (true)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var batch = await read(after);
            if (batch.Count == 0)
            {
                return done;
            }

            var ids = batch.Select(row => row.Id).ToArray();
            var values = batch.Select(row => Encrypt(protector, row, context(row.Id))).ToArray();
            var written = await write(ids, values);
            if (written != batch.Count)
            {
                throw new InvalidOperationException($"{batch.Count} notes were read and {written} written, starting at row {ids[0]}.");
            }

            // With the first change, in the same transaction: the old copies are still on disk until NoteCleanUp has run.
            // The text is NoteCleanUp.Marker; the tenant rules read the statement from the source, so it stands here in full.
            await db.Database.ExecuteSqlAsync($"COMMENT ON TABLE hr.audit_logs IS 'clean-up of plain notes pending'", ct);
            // Once COMMIT is sent, abandoning it leaves the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
            done += batch.Count;
            after = ids[^1];
        }
    }

    // The plain value is removed, so the new one is read back before it is relied on.
    private static string Encrypt(IFieldProtector protector, Stored row, string context)
    {
        var value = protector.Protect(row.Text, context);
        return string.Equals(protector.Unprotect(value, context), row.Text, StringComparison.Ordinal)
            ? value
            : throw new InvalidOperationException($"The encrypted note of row {row.Id} does not read back.");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Encrypted {Notes} candidate notes and {Reasons} history texts of company {TenantId} in {ElapsedMs} ms.")]
    private static partial void Encrypted(ILogger logger, int notes, int reasons, string tenantId, long elapsedMs);

    private sealed record Stored(Guid Id, string Text);
}
