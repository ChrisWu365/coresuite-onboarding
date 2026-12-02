using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Sites.CreateSite;

public sealed record CreateSiteRequest(string Name, string Address);

public sealed class CreateSiteValidator : AbstractValidator<CreateSiteRequest>
{
    public CreateSiteValidator()
    {
        RuleFor(request => request.Name).SiteName();
        RuleFor(request => request.Address).SiteAddress();
    }
}

public sealed class CreateSiteHandler(HrDbContext db)
{
    public Task<Result<SiteResponse>> HandleAsync(CreateSiteRequest request, CancellationToken ct)
    {
        var site = new Site(request.Name, request.Address);
        db.Sites.Add(site);

        return db.SaveWithUniqueNameAsync(site, ct);
    }
}
