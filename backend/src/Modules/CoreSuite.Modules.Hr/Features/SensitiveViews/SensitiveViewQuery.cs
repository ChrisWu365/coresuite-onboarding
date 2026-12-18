using CoreSuite.Modules.Hr.SensitiveViews;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.SensitiveViews;

/// <summary>One page of the log of a record, newest first (AC-41.15). Shared by the candidate and the employee list.</summary>
internal static class SensitiveViewQuery
{
    public const int PageSize = 20;

    /// <param name="entries">The entries of the record (the candidate's, or the employee's with its source candidate's).</param>
    /// <param name="before">The id of the last entry of the previous page; one that is not among <paramref name="entries"/> gives an empty page.</param>
    /// <param name="ct">Cancels the read.</param>
    /// <param name="markCandidateEntries">True on an employee's list: entries written on the candidate record are marked <c>asCandidate</c>.</param>
    public static async Task<SensitiveViewPage> ReadPageAsync(
        this IQueryable<SensitiveView> entries, Guid? before, bool markCandidateEntries, CancellationToken ct)
    {
        if (before is { } cursorId)
        {
            var cursor = await entries.Where(view => view.Id == cursorId).Select(view => new { view.ViewedAt, view.Id }).SingleOrDefaultAsync(ct);
            if (cursor is null)
            {
                return new SensitiveViewPage([], false);
            }

            // Same order as the sort below: time, then id, both descending, so entries made at the same moment never repeat or vanish.
            entries = entries.Where(view => view.ViewedAt < cursor.ViewedAt || (view.ViewedAt == cursor.ViewedAt && view.Id.CompareTo(cursor.Id) < 0));
        }

        var rows = await entries.OrderByDescending(view => view.ViewedAt).ThenByDescending(view => view.Id).Take(PageSize + 1)
            .Select(view => new SensitiveViewEntry(
                view.Id, view.ViewerEmail, view.Personal, view.Health, view.Pay, view.Item, view.Purpose, view.ViewedAt,
                markCandidateEntries && view.CandidateId != null))
            .ToListAsync(ct);
        return new SensitiveViewPage([.. rows.Take(PageSize)], rows.Count > PageSize);
    }
}
