using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Sites.UpdateSite;

public sealed record UpdateSiteRequest(string Name, string Address);

public sealed class UpdateSiteValidator : AbstractValidator<UpdateSiteRequest>
{
    public UpdateSiteValidator()
    {
        RuleFor(request => request.Name).SiteName();
        RuleFor(request => request.Address).SiteAddress();
    }
}

public sealed class UpdateSiteHandler(HrDbContext db)
{
    public async Task<Result<SiteResponse>> HandleAsync(Guid id, UpdateSiteRequest request, CancellationToken ct)
    {
        var site = await db.Sites.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (site is null)
        {
            return Result.Failure<SiteResponse>(SiteErrors.NotFound);
        }

        site.Update(request.Name, request.Address);

        return await db.SaveWithUniqueNameAsync(site, ct);
    }
}
