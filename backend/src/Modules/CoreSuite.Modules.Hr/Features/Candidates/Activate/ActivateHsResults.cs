using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.Activate;

/// <summary>Hands out one microsecond-spaced timestamp after another, so audit rows of one transaction keep their order.</summary>
internal sealed class AuditClock(DateTimeOffset start)
{
    private int _count;

    public DateTimeOffset Next() => start.AddTicks(_count++ * TimeSpan.TicksPerMicrosecond);
}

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
    /// A document published after the invite, or a mandatory document created since, was never shown to the candidate: the new
    /// employee gets a <c>Pending</c> row and one link email through the existing assignment path. Each document row is locked
    /// (<c>FOR UPDATE</c>, in id order) so a publish at the same moment either lands before this read or retargets this employee after.
    /// </summary>
    public static async Task AssignNewerHsDocumentsAsync(
        this HrDbContext db, Employee employee, HashSet<(Guid DocumentId, int Version)> acknowledged, string actor, AuditClock clock, CancellationToken ct)
    {
        var candidates = await db.HsDocuments.AsNoTracking()
            .Where(document => document.IsActive && document.IsMandatory)
            .OrderBy(document => document.Id)
            .Select(document => document.Id)
            .ToListAsync(ct);
        foreach (var documentId in candidates)
        {
            if (await db.LockHsDocumentByIdAsync(documentId, ct) is { IsActive: true, IsMandatory: true } document
                && !acknowledged.Contains((document.Id, document.CurrentVersion)))
            {
                await db.AssignCurrentVersionAsync(document, [employee.Id], actor, clock.Next(), ct);
            }
        }
    }
}
