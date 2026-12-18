using CoreSuite.Modules.Hr.Features;

namespace CoreSuite.UnitTests;

/// <summary>The server-made masks keep the rules of the former frontend mask helpers (AC-28.2, AC-28.4, slice 41).</summary>
public class SensitiveMaskTests
{
    [Theory]
    [Trait("AC", "AC-41.1")]
    [Trait("AC", "AC-28.2")]
    [Trait("AC", "AC-28.4")]
    [InlineData("49-091-850", 3, "••-•••-850")]
    [InlineData("049091850", 3, "••••••850")]
    [InlineData("12-3456-7890123-00", 4, "••-••••-•••••23-00")]
    [InlineData("12", 4, "••")]
    [InlineData("1234", 4, "••••")]
    [InlineData("", 4, "")]
    public void Digits_keeps_only_the_last_digits_and_never_shows_a_short_value_in_full(string value, int keep, string expected) =>
        Assert.Equal(expected, SensitiveMask.Digits(value, keep));

    [Theory]
    [Trait("AC", "AC-41.1")]
    [Trait("AC", "AC-28.2")]
    [InlineData(1990, 4, 2, "•• ••• 1990")]
    [InlineData(2027, 3, 1, "•• ••• 2027")]
    public void Date_keeps_only_the_year(int year, int month, int day, string expected) =>
        Assert.Equal(expected, SensitiveMask.Date(new DateOnly(year, month, day)));

    [Theory]
    [Trait("AC", "AC-41.1")]
    [Trait("AC", "AC-28.2")]
    [Trait("AC", "AC-28.4")]
    [InlineData("1 Queen Street, Auckland", "•••, Auckland")]
    [InlineData("Flat 2, 1 Queen Street, Auckland 1010", "•••, Auckland 1010")]
    [InlineData("1 Queen Street", "•••")]
    [InlineData("1 Queen Street,", "•••")]
    public void Address_keeps_the_part_after_the_last_comma(string address, string expected) =>
        Assert.Equal(expected, SensitiveMask.Address(address));

    [Theory]
    [Trait("AC", "AC-41.1")]
    [Trait("AC", "AC-28.2")]
    [InlineData("203.0.113.7", "203.0.•••.•••")]
    [InlineData("2001:db8::1", "2001:•••")]
    [InlineData("::1", "•••")]
    [InlineData("unknown", "•••")]
    public void Ip_keeps_the_first_parts_and_masks_anything_else(string ip, string expected) =>
        Assert.Equal(expected, SensitiveMask.Ip(ip));

    [Theory]
    [Trait("AC", "AC-41.1")]
    [Trait("AC", "AC-28.2")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0) Chrome/120", "Mozilla/5.0 •••")]
    [InlineData("TestBrowser/1.0", "TestBrowser/1.0 •••")]
    [InlineData("  ", "•••")]
    public void UserAgent_keeps_the_first_word(string agent, string expected) =>
        Assert.Equal(expected, SensitiveMask.UserAgent(agent));
}
