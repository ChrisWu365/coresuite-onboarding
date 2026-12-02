using CoreSuite.Modules.Hr.Sites;

namespace CoreSuite.Modules.Hr.Features.Sites;

public sealed record SiteResponse(
    Guid Id,
    string Name,
    string Address,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    internal static SiteResponse From(Site site) =>
        new(site.Id, site.Name, site.Address, site.IsActive, site.CreatedAt, site.UpdatedAt);
}

/// <summary>Expected business failures of the site slices; the controller maps each to its HTTP status.</summary>
internal static class SiteErrors
{
    public const string NotFound = "Site not found.";

    public const string DuplicateName = "A site with this name already exists.";
}
