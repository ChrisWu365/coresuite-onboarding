namespace CoreSuite.Modules.Hr;

/// <summary>"Today" as the business sees it: the calendar day in New Zealand, not in UTC.</summary>
internal static class WorkCalendar
{
    private static readonly TimeZoneInfo Auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Auckland).DateTime);
}
