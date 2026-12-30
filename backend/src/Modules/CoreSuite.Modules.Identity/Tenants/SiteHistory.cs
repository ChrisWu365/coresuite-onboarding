using CoreSuite.Modules.Identity.Security;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>A limit in the words of the member history (slice 55): the names of the sites, cut at the end when too long.</summary>
public static class SiteHistory
{
    public static string Describe(bool siteLimited, IReadOnlyList<string> names, int maxLength)
    {
        if (!siteLimited)
        {
            return "All sites";
        }

        if (names.Count == 0)
        {
            return "Only: no site";
        }

        var kept = names.Count;
        var text = Only(names, kept);
        while (text.Length > maxLength && kept > 0)
        {
            kept--;
            text = Only(names, kept);
        }

        return text;
    }

    public static string Change(bool wasLimited, IReadOnlyList<string> before, bool isLimited, IReadOnlyList<string> after)
    {
        const int half = (AuditLog.NoteMaxLength / 2) - 2;
        return $"{Describe(wasLimited, before, half)} → {Describe(isLimited, after, half)}";
    }

    public static string Invited(string roleName, IReadOnlyList<string> names)
    {
        var only = Describe(siteLimited: true, names, AuditLog.NoteMaxLength - roleName.Length - 2);
        return $"{roleName}, {char.ToLowerInvariant(only[0])}{only[1..]}";
    }

    private static string Only(IReadOnlyList<string> names, int kept)
    {
        var shown = $"Only: {string.Join(", ", names.Take(kept))}";
        return kept == names.Count ? shown : $"{shown} and {names.Count - kept} more";
    }
}
