using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.ListSensitiveViews;

/// <summary>The log of a candidate record (slice 41). Unknown candidate: 404, so a foreign tenant's id looks like any unknown id.</summary>
public sealed class ListCandidateSensitiveViewsHandler(HrDbContext db)
{
    public async Task<Result<SensitiveViewPage>> HandleAsync(Guid id, Guid? before, CancellationToken ct) =>
        await db.Candidates.AsNoTracking().AnyAsync(row => row.Id == id, ct)
            ? Result.Success(await db.SensitiveViews.AsNoTracking().Where(view => view.CandidateId == id).ReadPageAsync(before, false, ct))
            : Result.Failure<SensitiveViewPage>(CandidateErrors.NotFound);
}
