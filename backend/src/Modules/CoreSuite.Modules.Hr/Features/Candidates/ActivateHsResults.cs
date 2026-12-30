using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>A locked H&amp;S version the candidate completed in the induction.</summary>
internal sealed record CompletedHsVersion(Guid HsDocumentId, int Version, DateTimeOffset CompletedAt);

/// <summary>How the H&amp;S side of an activation is written: the onboarding results first, then whatever is newer.</summary>
internal static class ActivateHsResults
{
    /// <summary>The versions the candidate completed, read from the rows locked at the invite (the candidate row is held, so they are final).</summary>
    public static async Task<List<CompletedHsVersion>> CompletedHsVersionsAsync(this HrDbContext db, Guid candidateId, CancellationToken ct)
    {
        var rows = await db.CandidateHsVersions.AsNoTracking()
            .Where(row => row.CandidateId == candidateId && row.CompletedAt != null)
            .ToListAsync(ct);
        var versionIds = rows.Select(row => row.HsDocumentVersionId).ToArray();
        var versions = await db.HsDocumentVersions.AsNoTracking().Where(version => versionIds.Contains(version.Id)).ToListAsync(ct);
        return [.. rows
            .Select(row => (row, version: versions.Single(version => version.Id == row.HsDocumentVersionId)))
            .Select(pair => new CompletedHsVersion(pair.version.HsDocumentId, pair.version.Version, pair.row.CompletedAt!.Value))
            .OrderBy(result => result.HsDocumentId)];
    }

    /// <summary>
    /// Queues an <c>Acknowledged</c> row per completed version: acknowledged when the candidate completed it, by no user
    /// (self-service, as through the employee link). Returns the (document, version) pairs, so they are never asked again.
    /// </summary>
    public static HashSet<(Guid DocumentId, int Version)> AcknowledgeOnboardingResults(
        this HrDbContext db, Employee employee, IEnumerable<CompletedHsVersion> completed, AuditClock clock)
    {
        HashSet<(Guid, int)> done = [];
        foreach (var result in completed.Where(result => done.Add((result.HsDocumentId, result.Version))))
        {
            var row = HsAcknowledgement.Create(employee.Id, result.HsDocumentId, result.Version, result.CompletedAt);
            row.Acknowledge(result.CompletedAt, null);
            db.HsAcknowledgements.Add(row);
            db.AddEmployeeAction(employee, EmployeeAuditActions.HsAcknowledged, AuditLog.CandidateActor, clock.Next(), $"{result.HsDocumentId} v{result.Version}");
        }

        return done;
    }

    /// <summary>
    /// Locks (<c>FOR UPDATE</c>, in id order, in one statement) every H&amp;S document this activation writes a row for: the active
    /// mandatory ones and the completed ones. Taken before the first acknowledgement is inserted, whose foreign key holds a key
    /// share of its document: two activations that inserted first and locked afterwards would wait for each other forever, and
    /// so would an assignment that holds a completed, no longer mandatory document and waits for a mandatory one.
    /// </summary>
    public static async Task<List<HsDocument>> LockActivationDocumentsAsync(
        this HrDbContext db, IEnumerable<CompletedHsVersion> completed, CancellationToken ct)
    {
        var mandatory = await db.HsDocuments.AsNoTracking()
            .Where(HsDocument.IsActiveMandatory)
            .Select(document => document.Id)
            .ToListAsync(ct);
        return await db.LockHsDocumentsByIdAsync([.. mandatory.Union(completed.Select(result => result.HsDocumentId))], ct);
    }

    /// <summary>
    /// A document published after the invite, or a mandatory document created since, was never shown to the candidate: the new
    /// employee gets a <c>Pending</c> row and one link email. The documents are the locked ones, so a publish either landed before
    /// or retargets this employee after. All rows are written before the email is queued: queueing between two documents could
    /// deadlock with an assignment of the later one. Returns whether an email was queued.
    /// </summary>
    public static async Task<bool> AssignNewerHsDocumentsAsync(
        this HrDbContext db, Employee employee, IEnumerable<HsDocument> locked, HashSet<(Guid DocumentId, int Version)> acknowledged,
        string actor, AuditClock clock, CancellationToken ct)
    {
        var added = false;
        foreach (var document in MandatoryHs.Missing(locked, acknowledged))
        {
            var written = await db.WriteCurrentVersionRowsAsync(document, [employee.Id], actor, clock.Next(), ct);
            added |= written.Added.Count > 0;
        }

        return added && (await db.QueueHsLinksAsync([employee.Id], clock.Next(), ct)).Count > 0;
    }
}
