using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>A candidate ready for activation and since when it has been waiting.</summary>
internal sealed record WaitingCandidate(Guid Id, string FullName, DateTimeOffset? Since);

/// <summary>
/// The order of "Ready to activate": the dashboard task lists it and "Next candidate to activate" takes its first (AC-48.11),
/// so the two cannot disagree.
/// </summary>
internal static class ReadyForActivationQueue
{
    public static async Task<List<WaitingCandidate>> LoadReadyForActivationAsync(this HrDbContext db, CancellationToken ct)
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
        return [.. rows.Select(row => new WaitingCandidate(row.Id, row.FullName, row.SortAt))];
    }
}
