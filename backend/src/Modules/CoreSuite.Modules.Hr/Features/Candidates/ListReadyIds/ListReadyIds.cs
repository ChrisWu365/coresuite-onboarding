using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.ListReadyIds;

/// <summary>The people ready to activate that a filter of the candidate list matches, as ids that the bulk activation can be given.</summary>
/// <param name="Ids">The first 500 of them, in the order of the list.</param>
/// <param name="TotalCount">Ready people that match, also beyond the first 500.</param>
public sealed record CandidateSelection(Guid[] Ids, int TotalCount);

public sealed class ListReadyCandidateIdsHandler(HrDbContext db, IFieldProtector protector)
{
    /// <summary>The same people as the list, in its order, of them only the ready ones; only ids are read, so nothing is decrypted.</summary>
    public async Task<Result<CandidateSelection>> HandleAsync(CandidateListFilter filter, CancellationToken ct)
    {
        if (ListSearch.Refusal(1, filter.Search) is { } refusal)
        {
            return Result.Failure<CandidateSelection>(refusal);
        }

        var now = DateTimeOffset.UtcNow;
        var listed = db.Candidates.AsNoTracking().Searched(filter, protector, now).Where(CandidateStages.IsReadyToActivate());
        if (filter.Tab is { } tab)
        {
            listed = listed.Where(CandidateListFilters.InTab(tab, now));
        }

        if (filter.Status is { } status)
        {
            listed = listed.Where(candidate => candidate.Status == status);
        }

        var total = await listed.CountAsync(ct);
        var ids = await listed.InOrder(filter.Sort).Take(BulkLimits.MaxPeople).Select(candidate => candidate.Id).ToArrayAsync(ct);
        return Result.Success(new CandidateSelection(ids, total));
    }
}
