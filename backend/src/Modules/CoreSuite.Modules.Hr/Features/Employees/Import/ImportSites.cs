using CoreSuite.Modules.Hr.Sites;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// Which site each name means (AC-54.16): names match ignoring case and extra spaces, several matches take the one written the
/// same except for case, and an unknown name becomes a new site. The import locks the sites it finds until its transaction ends.
/// </summary>
internal static class ImportSites
{
    public static async Task ApplyAsync(HrDbContext db, IReadOnlyList<ImportDraft> drafts, bool forUse, CancellationToken ct)
    {
        var placed = drafts
            .Where(draft => !draft.IsSkipped && draft.Values.SiteName is not null && !draft.HasError(ImportColumn.SiteName))
            .ToList();
        var names = placed.Select(draft => draft.Values.SiteName!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var matched = forUse ? await db.FindSitesByNameForUseAsync(names, ct) : await db.FindSitesByNameAsync(names, ct);
        var found = matched.ToLookup(match => match.Input, StringComparer.Ordinal);
        foreach (var draft in placed)
        {
            var matches = found[draft.Values.SiteName!].ToList();
            var sites = matches.Where(match => match.SiteId is not null).ToList();
            if (sites.Count == 0)
            {
                draft.NewSiteKey = matches[0].Key;
            }
            else if ((sites.Count == 1 ? sites[0] : sites.SingleOrDefault(match => match.Exact == true)) is not { } site)
            {
                draft.Error(ImportColumn.SiteName, "Several sites have this name. Write it exactly like the one you mean, or rename one.");
            }
            else if (site.IsActive != true)
            {
                draft.Error(ImportColumn.SiteName, "This site is deactivated: activate it or choose another.");
            }
            else
            {
                draft.SiteId = site.SiteId;
            }
        }
    }
}
