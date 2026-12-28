namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

/// <summary>One person or item behind a task, with the time it started waiting.</summary>
internal sealed record TaskSubject(Guid Id, string Name, DateTimeOffset? Since);

/// <summary>Builds the task rows of the overview from subjects that are already ordered oldest first.</summary>
internal static class TaskRows
{
    /// <summary>The names shown on a row; the rest are only counted ("and N more" is the page's wording).</summary>
    public const int MaxNames = 3;

    /// <summary>
    /// The row for a task, or <c>null</c> when nothing is open (a zero count is never listed). <paramref name="linksToSubject"/> is
    /// false only for tasks about items rather than people; otherwise a single subject is carried. <paramref name="total"/> is the count
    /// when <paramref name="subjects"/> holds only the oldest few of a larger set.
    /// </summary>
    public static DashboardTask? Build(
        DashboardTaskKind kind, bool overdue, IReadOnlyList<TaskSubject> subjects, bool linksToSubject = true, string? detail = null, int? total = null) =>
        subjects.Count == 0
            ? null
            : new DashboardTask(
                kind,
                overdue,
                total ?? subjects.Count,
                [.. subjects.Take(MaxNames).Select(subject => subject.Name)],
                linksToSubject && (total ?? subjects.Count) == 1 ? subjects[0].Id : null,
                subjects[0].Since,
                detail);

    /// <summary>Overdue rows first, then the pending ones; each group keeps the order the caller gave (the AC order).</summary>
    public static IReadOnlyList<DashboardTask> Order(params DashboardTask?[] rows) =>
        [.. rows.OfType<DashboardTask>().OrderBy(row => row.Overdue ? 0 : 1)];
}
