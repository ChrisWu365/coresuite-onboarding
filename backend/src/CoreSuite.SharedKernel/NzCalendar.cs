namespace CoreSuite.SharedKernel;

/// <summary>The business calendar: the day in New Zealand (<c>Pacific/Auckland</c>), not in UTC. The one definition of "today" and of where a day ends.</summary>
public static class NzCalendar
{
    private static readonly TimeZoneInfo Auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    /// <summary>A moment as New Zealanders read it: <c>4 March 2026 at 14:05</c>.</summary>
    public static string DateAndTime(DateTimeOffset moment) =>
        TimeZoneInfo.ConvertTime(moment, Auckland).ToString("d MMMM yyyy 'at' HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The New Zealand calendar day of the moment.</summary>
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Auckland).DateTime);

    /// <summary>The UTC moment the given New Zealand day ends, which is the start of the next day there (a day is 23 or 25 hours long when the clocks change).</summary>
    public static DateTimeOffset StartOfNextDay(DateOnly day) =>
        new(TimeZoneInfo.ConvertTimeToUtc(day.AddDays(1).ToDateTime(TimeOnly.MinValue), Auckland), TimeSpan.Zero);

    /// <summary>The last New Zealand day with access for an end-of-access moment made by <see cref="StartOfNextDay"/>.</summary>
    public static DateOnly LastDayWith(DateTimeOffset endOfAccess) => Today(endOfAccess).AddDays(-1);
}
