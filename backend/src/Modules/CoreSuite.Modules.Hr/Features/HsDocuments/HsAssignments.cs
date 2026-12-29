using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.HsDocuments;

internal readonly record struct AssignmentOutcome(int Assigned, int AlreadyAssigned, int EmailsQueued);

/// <summary>
/// The one place that creates <c>Pending</c> rows: the assign endpoint and the retarget inside a publish both use it.
/// Both callers hold the H&amp;S document row (<c>FOR UPDATE</c>) and have share-locked the employees, and both run
/// inside their own open transaction, which commits these rows together with the caller's change.
/// </summary>
internal static class HsAssignments
{
    /// <summary>
    /// Gives each employee a <c>Pending</c> row for the document's current version unless one exists (AC-05.7), and queues a link
    /// email for those who got one.
    /// </summary>
    public static async Task<AssignmentOutcome> AssignCurrentVersionAsync(
        this HrDbContext db, HsDocument document, IReadOnlyCollection<Guid> employeeIds, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var written = await db.WriteCurrentVersionRowsAsync(document, employeeIds, actor, now, ct);
        // The link email job joins the assignment's transaction (AC-05.11); an employee who already has one pending is skipped.
        var queued = await db.QueueHsLinksAsync(written.Added, now.ToUniversalTime(), ct);
        return new AssignmentOutcome(written.Added.Count, written.AlreadyAssigned, queued.Count);
    }

    /// <summary>
    /// The rows of one document, without queueing: a caller with several documents writes all of them first and queues once, so it
    /// never holds the link queue lock while it still waits for a document. The rows come from the domain factories but are written
    /// with one set-based statement each (acknowledgements, audit rows): an "assign to all" covers the whole workforce, and tracking
    /// 2N entities in EF took 6 s for 20,000 employees (measured in Slice 05 cycle 2a). A duplicate row raises a
    /// <see cref="PostgresException"/> here, not a <see cref="DbUpdateException"/>.
    /// </summary>
    public static async Task<(List<Guid> Added, int AlreadyAssigned)> WriteCurrentVersionRowsAsync(
        this HrDbContext db, HsDocument document, IReadOnlyCollection<Guid> employeeIds, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var at = now.ToUniversalTime();
        var ids = employeeIds.ToArray();
        var holders = (await db.HsAcknowledgements.AsNoTracking()
            .Where(row => row.HsDocumentId == document.Id && row.DocumentVersion == document.CurrentVersion && ids.Contains(row.EmployeeId))
            .Select(row => row.EmployeeId)
            .ToListAsync(ct)).ToHashSet();

        var rows = ids.Where(id => !holders.Contains(id))
            .Select(id => HsAcknowledgement.Create(id, document.Id, document.CurrentVersion, at))
            .ToList();
        if (rows.Count > 0)
        {
            var detail = $"{document.Id} v{document.CurrentVersion}";
            await db.InsertAcknowledgementsAsync(rows, ct);
            await db.InsertAuditLogsAsync(
                [.. rows.Select(row => new AuditLog(AuditLog.EmployeeEntity, row.EmployeeId, EmployeeAuditActions.HsAssigned, null, null, detail, actor, at))],
                ct);
        }

        return ([.. rows.Select(row => row.EmployeeId)], holders.Count);
    }

    private static Task<int> InsertAcknowledgementsAsync(this HrDbContext db, List<HsAcknowledgement> rows, CancellationToken ct)
    {
        var ids = rows.Select(row => row.Id).ToArray();
        var employees = rows.Select(row => row.EmployeeId).ToArray();
        var first = rows[0];
        return db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.hs_acknowledgements (id, tenant_id, employee_id, hs_document_id, document_version, status, assigned_at)
            SELECT row.id, {db.RequiredTenantId()}, row.employee_id, {first.HsDocumentId}, {first.DocumentVersion}, {first.Status.ToString()}, {first.AssignedAt}
            FROM unnest({ids}, {employees}) AS row(id, employee_id)
            """, ct);
    }

    /// <summary>
    /// After a publish: every eligible employee who holds any row of the document gets a <c>Pending</c> row for the
    /// new version; older rows stay untouched (AC-05.9). The holders cannot change meanwhile because every assign and
    /// publish of this document waits for its row lock. Returns how many rows were added.
    /// </summary>
    public static async Task<int> RetargetAsync(
        this HrDbContext db, HsDocument document, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var holders = await db.HsAcknowledgements.AsNoTracking()
            .Where(row => row.HsDocumentId == document.Id)
            .Select(row => row.EmployeeId)
            .Distinct()
            .ToArrayAsync(ct);
        var locked = await db.LockEmployeesForUseAsync(holders, ct);
        var eligible = locked.Where(employee => HsAcknowledgement.IsEligible(employee.Status)).Select(employee => employee.Id).ToList();
        return (await db.AssignCurrentVersionAsync(document, eligible, actor, now, ct)).Assigned;
    }

    /// <summary>Pending and acknowledged rows of each document's current version.</summary>
    public static async Task<Dictionary<Guid, (int Pending, int Acknowledged)>> CountCurrentVersionAsync(
        this HrDbContext db, IReadOnlyCollection<HsDocument> documents, CancellationToken ct)
    {
        var ids = documents.Select(document => document.Id).ToArray();
        var rows = await db.HsAcknowledgements.AsNoTracking()
            .Where(row => ids.Contains(row.HsDocumentId))
            .Join(db.HsDocuments, row => row.HsDocumentId, document => document.Id, (row, document) => new { row, document.CurrentVersion })
            .Where(pair => pair.row.DocumentVersion == pair.CurrentVersion)
            .GroupBy(pair => new { pair.row.HsDocumentId, pair.row.Status })
            .Select(group => new { group.Key.HsDocumentId, group.Key.Status, Count = group.Count() })
            .ToListAsync(ct);
        return documents.ToDictionary(
            document => document.Id,
            document => (
                rows.Where(row => row.HsDocumentId == document.Id && row.Status == HsAcknowledgementStatus.Pending).Sum(row => row.Count),
                rows.Where(row => row.HsDocumentId == document.Id && row.Status == HsAcknowledgementStatus.Acknowledged).Sum(row => row.Count)));
    }
}
