using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Sites.GetSite;

public sealed class GetSiteHandler(HrDbContext db)
{
    public async Task<Result<SiteResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        var site = await db.Sites.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);

        return site is null
            ? Result.Failure<SiteResponse>(SiteErrors.NotFound)
            : Result.Success(SiteResponse.From(site));
    }
}
