using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

/// <summary>The tasks about people joining: expired links, candidates to review and candidates ready to activate.</summary>
internal sealed class OnboardingTasks(HrDbContext db)
{
    public async Task<IReadOnlyList<DashboardTask>> LoadAsync(DateTimeOffset now, CancellationToken ct) =>
        TaskRows.Order(
            TaskRows.Build(DashboardTaskKind.LinkExpired, overdue: true, await ExpiredLinksAsync(now, ct), linksToSubject: true),
            TaskRows.Build(DashboardTaskKind.ToReview, overdue: false, await ToReviewAsync(ct)),
            TaskRows.Build(DashboardTaskKind.ReadyToActivate, overdue: false, await ReadyAsync(ct)));

    private async Task<IReadOnlyList<TaskSubject>> ExpiredLinksAsync(DateTimeOffset now, CancellationToken ct)
    {
        // Only where the machine permits a resend: an expired link on a candidate in review or finished needs no action.
        var statuses = Candidate.StatusesAllowingLinkResend.ToArray();
        var rows = await db.Candidates.AsNoTracking()
            .Where(candidate => statuses.Contains(candidate.Status) && candidate.TokenExpiresAt <= now)
            .OrderBy(candidate => candidate.TokenExpiresAt).ThenBy(candidate => candidate.Id)
            .Select(candidate => new { candidate.Id, candidate.FullName, candidate.TokenExpiresAt })
            .ToListAsync(ct);
        return [.. rows.Select(row => new TaskSubject(row.Id, row.FullName, row.TokenExpiresAt))];
    }

    private async Task<IReadOnlyList<TaskSubject>> ToReviewAsync(CancellationToken ct)
    {
        // Oldest submission first (the longest wait is reviewed first); the version 7 id settles equal timestamps.
        var rows = await db.Candidates.AsNoTracking()
            .Where(candidate => candidate.Status == CandidateStatus.PendingReview)
            .OrderBy(candidate => candidate.SubmittedAt).ThenBy(candidate => candidate.Id)
            .Select(candidate => new { candidate.Id, candidate.FullName, candidate.SubmittedAt })
            .ToListAsync(ct);
        return [.. rows.Select(row => new TaskSubject(row.Id, row.FullName, row.SubmittedAt))];
    }

    private async Task<IReadOnlyList<TaskSubject>> ReadyAsync(CancellationToken ct)
    {
        // Oldest first by COALESCE(signed_at, updated_at): the declaration signature, or for a candidate a data migration moved
        // to ReadyForActivation (no induction row) its last change, only to place it in the list.
        var rows = await db.Candidates.AsNoTracking()
            .Where(candidate => candidate.Status == CandidateStatus.ReadyForActivation)
            .GroupJoin(db.HsInductions, candidate => candidate.Id, induction => induction.CandidateId, (candidate, inductions) => new { candidate, inductions })
            .SelectMany(pair => pair.inductions.DefaultIfEmpty(), (pair, induction) => new
            {
                pair.candidate.Id,
                pair.candidate.FullName,
                SortAt = induction == null ? pair.candidate.UpdatedAt : induction.SignedAt,
            })
            .OrderBy(row => row.SortAt).ThenBy(row => row.Id)
            .ToListAsync(ct);
        return [.. rows.Select(row => new TaskSubject(row.Id, row.FullName, row.SortAt))];
    }
}
