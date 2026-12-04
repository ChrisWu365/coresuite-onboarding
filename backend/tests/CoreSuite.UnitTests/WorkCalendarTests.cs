using CoreSuite.Modules.Hr;

namespace CoreSuite.UnitTests;

public class WorkCalendarTests
{
    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    [Theory]
    // Winter (NZST, UTC+12): Auckland midnight is 12:00 UTC.
    [InlineData(2026, 7, 10, 11, 59, 2026, 7, 10)]
    [InlineData(2026, 7, 10, 12, 0, 2026, 7, 11)]
    // Summer (NZDT, UTC+13): Auckland midnight is 11:00 UTC.
    [InlineData(2026, 12, 10, 10, 59, 2026, 12, 10)]
    [InlineData(2026, 12, 10, 11, 0, 2026, 12, 11)]
    // DST starts 2026-09-27 02:00 NZST: the 27th begins at 12:00 UTC on the 26th (UTC+12), the 28th at 11:00 UTC on the 27th (UTC+13).
    [InlineData(2026, 9, 26, 11, 59, 2026, 9, 26)]
    [InlineData(2026, 9, 26, 12, 0, 2026, 9, 27)]
    [InlineData(2026, 9, 27, 10, 59, 2026, 9, 27)]
    [InlineData(2026, 9, 27, 11, 0, 2026, 9, 28)]
    // DST ends 2027-04-04 03:00 NZDT: the 4th (a 25-hour day) begins at 11:00 UTC on the 3rd (UTC+13), the 5th at 12:00 UTC on the 4th (UTC+12).
    [InlineData(2027, 4, 3, 10, 59, 2027, 4, 3)]
    [InlineData(2027, 4, 3, 11, 0, 2027, 4, 4)]
    [InlineData(2027, 4, 4, 11, 59, 2027, 4, 4)]
    [InlineData(2027, 4, 4, 12, 0, 2027, 4, 5)]
    [Trait("AC", "AC-03.32")]
    public void Today_is_the_Auckland_calendar_day(int y, int mo, int d, int h, int mi, int ey, int emo, int ed) =>
        Assert.Equal(new DateOnly(ey, emo, ed), WorkCalendar.Today(Utc(y, mo, d, h, mi)));
}
