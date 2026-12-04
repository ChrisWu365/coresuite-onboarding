using CoreSuite.SharedKernel;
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
    public static readonly Error NotFound = new(ErrorKind.NotFound, "site_not_found", "Site not found.");

    // Reported under "name", so a form can show it next to the field.
    public static readonly Error DuplicateName = new(ErrorKind.Conflict, "site_duplicate_name", "A site with this name already exists.", "name");

    // The count lets the client ask for confirmation; the 409 is reported under "status" (no single field is at fault).
    public static Error HasActiveAssignments(int count) => new(
        ErrorKind.Conflict,
        "site_has_active_assignments",
        $"The site has {count} active assignment(s). Deactivating it ends them.",
        Extensions: new Dictionary<string, object?> { ["activeAssignmentCount"] = count });
}
