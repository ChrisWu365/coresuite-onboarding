using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Sites.SetSiteActive;

// Required in the payload: a body without the flag must be rejected, not read as "deactivate".
public sealed record SetSiteActiveRequest([property: JsonRequired] bool IsActive);

public sealed class SetSiteActiveHandler(HrDbContext db)
{
    public async Task<Result<SiteResponse>> HandleAsync(Guid id, SetSiteActiveRequest request, CancellationToken ct)
    {
        var site = await db.Sites.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (site is null)
        {
            return Result.Failure<SiteResponse>(SiteErrors.NotFound);
        }

        // Setting the flag to its current value is allowed and changes nothing.
        if (request.IsActive)
        {
            site.Activate();
        }
        else
        {
            site.Deactivate();
        }

        await db.SaveChangesAsync(ct);

        return Result.Success(SiteResponse.From(site));
    }
}
