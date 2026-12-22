using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The end of a company's last day with access is the start of the next New Zealand day, in UTC (AC-34.12).</summary>
public class NzCalendarTests
{
    private static DateTimeOffset Utc(int year, int month, int day, int hour) => new(year, month, day, hour, 0, 0, TimeSpan.Zero);

    [Theory]
    [Trait("AC", "AC-34.12")]
    // Winter (NZST, UTC+12): the day ends at 12:00 UTC.
    [InlineData(2026, 7, 10, 2026, 7, 10, 12)]
    // Summer (NZDT, UTC+13): the day ends at 11:00 UTC.
    [InlineData(2026, 12, 10, 2026, 12, 10, 11)]
    // DST starts 2026-09-27 02:00: the 27th is a 23-hour day, so its end is 11:00 UTC on the 27th.
    [InlineData(2026, 9, 27, 2026, 9, 27, 11)]
    // DST ends 2027-04-04 03:00: the 4th is a 25-hour day and ends at 12:00 UTC on the 4th.
    [InlineData(2027, 4, 4, 2027, 4, 4, 12)]
    // A month and year boundary.
    [InlineData(2026, 12, 31, 2026, 12, 31, 11)]
    public void The_end_of_a_day_is_the_start_of_the_next_day_in_Auckland(int y, int mo, int d, int ey, int emo, int ed, int eh) =>
        Assert.Equal(Utc(ey, emo, ed, eh), NzCalendar.StartOfNextDay(new DateOnly(y, mo, d)));

    [Theory]
    [Trait("AC", "AC-34.12")]
    [InlineData(2026, 7, 10)]
    [InlineData(2026, 9, 27)]
    [InlineData(2027, 4, 4)]
    [InlineData(2026, 12, 31)]
    public void The_last_day_is_read_back_from_the_stored_moment_and_access_ends_exactly_there(int y, int mo, int d)
    {
        var day = new DateOnly(y, mo, d);
        var end = NzCalendar.StartOfNextDay(day);

        Assert.Equal(day, NzCalendar.LastDayWith(end));
        Assert.Equal(day, NzCalendar.Today(end.AddTicks(-1)));
        Assert.Equal(day.AddDays(1), NzCalendar.Today(end));
    }
}
