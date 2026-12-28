using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

/// <summary>The tasks about people joining: expired links, candidates to review and candidates ready to activate.</summary>
internal sealed class OnboardingTasks(HrDbContext db)
{
    public async Task<IReadOnlyList<DashboardTask>> LoadAsync(DateTimeOffset now, CancellationToken ct) =>
        TaskRows.Order(
            TaskRows.Build(DashboardTaskKind.LinkExpired, overdue: true, await ExpiredLinksAsync(now, ct)),
            TaskRows.Build(DashboardTaskKind.ToReview, overdue: false, await ToReviewAsync(ct)),
            TaskRows.Build(DashboardTaskKind.ReadyToActivate, overdue: false, await ReadyAsync(ct)));

    private async Task<IReadOnlyList<TaskSubject>> ExpiredLinksAsync(DateTimeOffset now, CancellationToken ct)
    {
        var rows = await db.Candidates.AsNoTracking()
            .Where(CandidateStages.LinkExpired(now))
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

    private async Task<IReadOnlyList<TaskSubject>> ReadyAsync(CancellationToken ct) =>
        [.. (await db.LoadReadyForActivationAsync(ct)).Select(row => new TaskSubject(row.Id, row.FullName, row.Since))];
}
