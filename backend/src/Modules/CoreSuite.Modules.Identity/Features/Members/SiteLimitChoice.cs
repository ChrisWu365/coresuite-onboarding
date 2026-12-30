using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Identity.Features.Members;

/// <summary>What setting a limit and inviting with one share: the shape of the request and the names of the chosen sites.</summary>
internal static class SiteLimitChoice
{
    public const int MaxSites = 100;

    public static void Check<T>(ValidationContext<T> context, bool siteLimited, IReadOnlyList<Guid>? siteIds)
    {
        var count = siteIds?.Count ?? 0;
        if (count > MaxSites)
        {
            context.AddFailure("SiteIds", $"Choose at most {MaxSites} sites.");
        }
        else if (!siteLimited && count > 0)
        {
            context.AddFailure("SiteIds", "Sites can be chosen only together with a limit.");
        }
    }

    /// <summary>The names of the chosen sites in the directory's order; null when one of them is not a site of the company.</summary>
    public static List<string>? NamesOf(IReadOnlyList<SiteEntry> sites, IReadOnlyCollection<Guid> chosen)
    {
        var names = sites.Where(site => chosen.Contains(site.Id)).Select(site => site.Name).ToList();
        return names.Count == chosen.Count ? names : null;
    }
}
