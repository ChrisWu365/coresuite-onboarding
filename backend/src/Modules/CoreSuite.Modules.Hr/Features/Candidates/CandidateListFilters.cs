using System.Linq.Expressions;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>What the candidate list and the ids for a bulk action share, so the two name the same people in the same order.</summary>
internal static class CandidateListFilters
{
    /// <summary>The search and the expired-link filter: what the counts of the tabs follow.</summary>
    public static IQueryable<Candidate> Searched(
        this IQueryable<Candidate> candidates, CandidateListFilter filter, IFieldProtector protector, DateTimeOffset now)
    {
        var found = candidates.Matching(filter.Search, protector);
        return filter.LinkExpired ? found.Where(CandidateStages.LinkExpired(now)) : found;
    }

    public static Expression<Func<Candidate, bool>> InTab(CandidateTab tab, DateTimeOffset now) => tab switch
    {
        CandidateTab.InProgress => CandidateStages.IsInProgress(),
        CandidateTab.NeedsYou => CandidateStages.NeedsYou(now),
        CandidateTab.WaitingOnCandidate => CandidateStages.WaitingOnCandidate(now),
        CandidateTab.Finished => CandidateStages.IsFinished(),
        _ => throw new ArgumentOutOfRangeException(nameof(tab), tab, null),
    };

    // The id settles equal values, so a row is on exactly one page.
    public static IOrderedQueryable<Candidate> InOrder(this IQueryable<Candidate> candidates, CandidateSort? sort) => sort switch
    {
        null or CandidateSort.Newest => candidates.OrderByDescending(candidate => candidate.CreatedAt).ThenByDescending(candidate => candidate.Id),
        CandidateSort.Oldest => candidates.OrderBy(candidate => candidate.CreatedAt).ThenBy(candidate => candidate.Id),
        CandidateSort.Name => candidates
            .OrderBy(candidate => EF.Functions.Collate(candidate.FullName, ListSearch.NameCollation)).ThenBy(candidate => candidate.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
    };
}
