using System.Globalization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr;

/// <summary>"Today" as the business sees it: the calendar day in New Zealand, not in UTC (<see cref="NzCalendar"/> holds the definition).</summary>
internal static class WorkCalendar
{
    private static readonly TimeZoneInfo Auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    /// <summary>The moment as New Zealand local time with its zone, e.g. <c>8 December 2026 14:05:09 NZDT</c>.</summary>
    public static string FormatNz(DateTimeOffset moment)
    {
        var local = TimeZoneInfo.ConvertTime(moment, Auckland);
        var zone = Auckland.IsDaylightSavingTime(local) ? "NZDT" : "NZST";
        return $"{local.ToString("d MMMM yyyy HH:mm:ss", CultureInfo.InvariantCulture)} {zone}";
    }

    /// <summary>The New Zealand calendar day of the moment, e.g. <c>8 December 2026</c>.</summary>
    public static string FormatNzDate(DateTimeOffset moment) =>
        Today(moment).ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    public static DateOnly Today(DateTimeOffset now) => NzCalendar.Today(now);
}
