using CoreSuite.Modules.Hr;

namespace CoreSuite.UnitTests;

public class NzTimeFormatTests
{
    [Trait("AC", "AC-14.3")]
    [Theory]
    [InlineData("2026-12-08T01:05:09Z", "8 December 2026 14:05:09 NZDT")]
    [InlineData("2026-07-01T00:00:00Z", "1 July 2026 12:00:00 NZST")]
    [InlineData("2026-04-04T13:59:59Z", "5 April 2026 02:59:59 NZDT")]
    [InlineData("2026-04-04T14:00:00Z", "5 April 2026 02:00:00 NZST")]
    public void The_new_zealand_time_carries_its_zone_abbreviation_across_the_dst_change(string utc, string expected)
    {
        Assert.Equal(expected, WorkCalendar.FormatNz(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Trait("AC", "AC-14.2")]
    [Fact]
    public void The_footer_date_is_the_new_zealand_day_not_the_utc_day()
    {
        Assert.Equal("9 December 2026", WorkCalendar.FormatNzDate(DateTimeOffset.Parse("2026-12-08T12:30:00Z", System.Globalization.CultureInfo.InvariantCulture)));
    }
}
