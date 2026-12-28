using System.Globalization;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>The dates a spreadsheet cell can hold: Excel's serial numbers and three text forms.</summary>
internal static class ImportDates
{
    private static readonly string[] TextForms = ["yyyy-MM-dd", "d/M/yyyy", "d-M-yyyy"];

    // Excel counts a 29 February 1900 that did not exist: from 1 March 1900 (serial 61) on, this day zero gives the right date.
    private static readonly DateOnly Epoch1900 = new(1899, 12, 30);

    private static readonly DateOnly Epoch1904 = new(1904, 1, 1);

    private const int FirstReliableSerial1900 = 61;

    /// <summary>The day of a serial number (the time of day is dropped), or <c>null</c> when it is no date.</summary>
    public static DateOnly? FromSerial(double serial, bool date1904)
    {
        var epoch = date1904 ? Epoch1904 : Epoch1900;
        var days = Math.Floor(serial);
        // Written so that NaN fails too.
        var inRange = days >= (date1904 ? 0 : FirstReliableSerial1900) && days <= DateOnly.MaxValue.DayNumber - epoch.DayNumber;
        return inRange ? epoch.AddDays((int)days) : null;
    }

    /// <summary>A date written as <c>2026-03-09</c>, <c>9/3/2026</c> or <c>9-3-2026</c> (day first).</summary>
    public static DateOnly? FromText(string text) =>
        DateOnly.TryParseExact(text, TextForms, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
