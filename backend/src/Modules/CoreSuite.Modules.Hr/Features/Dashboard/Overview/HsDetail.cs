namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

public static class HsDetail
{
    /// <summary>
    /// "<c>Title vN</c>" when every pending acknowledgement is for the same document version, otherwise <c>null</c> (a row about
    /// several documents has no single one to name).
    /// </summary>
    public static string? Describe(IEnumerable<(Guid DocumentId, string Title, int Version)> pending)
    {
        var distinct = pending.Distinct().Take(2).ToList();
        return distinct.Count == 1 ? $"{distinct[0].Title} v{distinct[0].Version}" : null;
    }
}
