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
        var found = db.Candidates.AsNoTracking().Matching(query.Search, protector);
        if (query.LinkExpired)
        {
            found = found.Where(CandidateStages.LinkExpired(now));
        }

        var counts = await CountAsync(found, now, ct);

        var listed = query.Tab is { } tab ? found.Where(InTab(tab, now)) : found;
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

        var candidates = await Ordered(listed, query.Sort ?? CandidateSort.Newest)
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
            })
            .SingleOrDefaultAsync(ct);

        // No matching candidate makes no group at all.
        return sums is null
            ? new CandidateCounts(0, 0, 0, 0)
            : new CandidateCounts(sums.NeedsYou + sums.Waiting, sums.NeedsYou, sums.Waiting, sums.Finished);
    }

    private static System.Linq.Expressions.Expression<Func<Candidate, bool>> InTab(CandidateTab tab, DateTimeOffset now) => tab switch
    {
        CandidateTab.InProgress => CandidateStages.IsInProgress(),
        CandidateTab.NeedsYou => CandidateStages.NeedsYou(now),
        CandidateTab.WaitingOnCandidate => CandidateStages.WaitingOnCandidate(now),
        CandidateTab.Finished => CandidateStages.IsFinished(),
        _ => throw new ArgumentOutOfRangeException(nameof(tab), tab, null),
    };

    // The id settles equal values, so a row is on exactly one page.
    private static IOrderedQueryable<Candidate> Ordered(IQueryable<Candidate> candidates, CandidateSort sort) => sort switch
    {
        CandidateSort.Newest => candidates.OrderByDescending(candidate => candidate.CreatedAt).ThenByDescending(candidate => candidate.Id),
        CandidateSort.Oldest => candidates.OrderBy(candidate => candidate.CreatedAt).ThenBy(candidate => candidate.Id),
        CandidateSort.Name => candidates
            .OrderBy(candidate => EF.Functions.Collate(candidate.FullName, ListSearch.NameCollation)).ThenBy(candidate => candidate.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
    };
}
