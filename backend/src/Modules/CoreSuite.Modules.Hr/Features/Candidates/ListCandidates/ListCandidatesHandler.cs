using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;

public sealed class ListCandidatesHandler(HrDbContext db, IFieldProtector protector)
{
    /// <summary>
    /// One page of the candidates that match every filter and the search. The counts of the tabs follow the search and the
    /// expired-link filter only. Only the rows of the page are read as entities, so only their fields are decrypted.
    /// </summary>
    public async Task<Result<CandidatePage>> HandleAsync(CandidateListQuery query, CancellationToken ct)
    {
        if (ListSearch.Refusal(query.Page, query.Search) is { } refusal)
        {
            return Result.Failure<CandidatePage>(refusal);
        }

        var now = DateTimeOffset.UtcNow;
        var found = db.Candidates.AsNoTracking().Searched(query, protector, now);

        var counts = await CountAsync(found, now, ct);

        var listed = query.Tab is { } tab ? found.Where(CandidateListFilters.InTab(tab, now)) : found;
        int total;
        if (query.Status is { } status)
        {
            listed = listed.Where(candidate => candidate.Status == status);
            total = await listed.CountAsync(ct);
        }
        else
        {
            // Taken from the counts shown beside the tabs, so the two never disagree. No tab: every candidate is in one of them.
            total = query.Tab switch
            {
                CandidateTab.InProgress => counts.InProgress,
                CandidateTab.NeedsYou => counts.NeedsYou,
                CandidateTab.WaitingOnCandidate => counts.WaitingOnCandidate,
                CandidateTab.Finished => counts.Finished,
                _ => counts.InProgress + counts.Finished,
            };
        }

        var candidates = await listed.InOrder(query.Sort)
            .Skip(ListSearch.SkippedBy(query.Page)).Take(ListSearch.PageSize)
            .ToListAsync(ct);

        return Result.Success(new CandidatePage(
            CandidateStages.Summarise(candidates, now), total, query.Page, ListSearch.PageSize, counts));
    }

    // One statement: separate counts could see a candidate change stage in between and count it twice or not at all.
    private static async Task<CandidateCounts> CountAsync(IQueryable<Candidate> found, DateTimeOffset now, CancellationToken ct)
    {
        var sums = await found
            .Select(CandidateStages.Flags(now))
            .GroupBy(_ => 1)
            .Select(group => new
            {
                NeedsYou = group.Sum(row => row.NeedsYou),
                Waiting = group.Sum(row => row.WaitingOnCandidate),
                Finished = group.Sum(row => row.Finished),
                Ready = group.Sum(row => row.ReadyToActivate),
            })
            .SingleOrDefaultAsync(ct);

        // No matching candidate makes no group at all.
        return sums is null
            ? new CandidateCounts(0, 0, 0, 0, 0)
            : new CandidateCounts(sums.NeedsYou + sums.Waiting, sums.NeedsYou, sums.Waiting, sums.Finished, sums.Ready);
    }
}
