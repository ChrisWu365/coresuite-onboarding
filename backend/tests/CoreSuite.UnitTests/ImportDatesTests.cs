using System.Globalization;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using CsCheck;

namespace CoreSuite.UnitTests;

public class ImportDatesTests
{
    private static readonly string[] Forms = ["yyyy-MM-dd", "d/M/yyyy", "d-M-yyyy", "dd/MM/yyyy"];

    // Serial 61 is 1 March 1900, the first day Excel's serial numbers are right (it believes in 29 February 1900).
    private static readonly Gen<DateOnly> Dates =
        Gen.Int[new DateOnly(1904, 1, 1).DayNumber, DateOnly.MaxValue.DayNumber].Select(DateOnly.FromDayNumber);

    [Fact]
    [Trait("AC", "AC-54.6")]
    public void Every_date_survives_both_serial_systems_and_every_text_form() => Dates.Sample(date =>
    {
        Assert.Equal(date, ImportDates.FromSerial(date.DayNumber - new DateOnly(1899, 12, 30).DayNumber, date1904: false));
        Assert.Equal(date, ImportDates.FromSerial(date.DayNumber - new DateOnly(1904, 1, 1).DayNumber, date1904: true));
        foreach (var format in Forms)
        {
            Assert.Equal(date, ImportDates.FromText(date.ToString(format, CultureInfo.InvariantCulture)));
        }
    }, iter: 2000);

    [Fact]
    [Trait("AC", "AC-54.6")]
    public void The_day_comes_first_and_the_time_of_a_serial_is_dropped()
    {
        Assert.Equal(new DateOnly(2026, 3, 9), ImportDates.FromText("9/3/2026"));
        Assert.Equal(new DateOnly(2026, 3, 9), ImportDates.FromSerial(46090.99, date1904: false));
        Assert.Equal(new DateOnly(1900, 3, 1), ImportDates.FromSerial(61, date1904: false));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e300)]
    [InlineData(2958466)]
    public void A_serial_outside_the_calendar_is_no_date(double serial) => Assert.Null(ImportDates.FromSerial(serial, date1904: false));

    [Theory]
    [InlineData("2026/03/09")]
    [InlineData("9 March 2026")]
    [InlineData("3/13/2026")]
    [InlineData("31/2/2026")]
    [InlineData("9/3/26")]
    public void Other_text_is_no_date(string text) => Assert.Null(ImportDates.FromText(text));
}
