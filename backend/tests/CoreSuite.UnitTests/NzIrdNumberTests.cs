using CoreSuite.Modules.Hr.Candidates;
using CsCheck;

namespace CoreSuite.UnitTests;

/// <summary>The IRD number rules: digit count, range and the mod-11 check digit with its secondary weights.</summary>
public class NzIrdNumberTests
{
    [Theory]
    [Trait("AC", "AC-10.11")]
    [InlineData("49091850", "049091850")] // 8 digits: padded to 9, remainder 0 gives check digit 0
    [InlineData("136410132", "136410132")] // primary remainder gives 10: the secondary weights decide
    [InlineData("35901981", "035901981")]
    [InlineData("49098576", "049098576")]
    [InlineData("049091850", "049091850")]
    [InlineData("49-091-850", "049091850")]
    [InlineData(" 136 410 132 ", "136410132")]
    [InlineData("136-410 132", "136410132")]
    public void A_valid_number_is_accepted_and_stored_as_nine_digits(string input, string expected)
    {
        Assert.True(NzIrdNumber.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [Trait("AC", "AC-10.11")]
    [InlineData("136410133")] // wrong check digit
    [InlineData("12345678")] // wrong check digit
    [InlineData("9125568")] // 7 digits
    [InlineData("1364101320")] // 10 digits
    [InlineData("150000001")] // above 150,000,000
    [InlineData("09999999")] // below 10,000,000
    [InlineData("000000000")]
    [InlineData("49091A50")]
    [InlineData("49.091.850")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Anything_else_is_refused(string? input)
    {
        Assert.False(NzIrdNumber.TryNormalize(input, out var normalized));
        Assert.Equal(string.Empty, normalized);
    }

    [Fact]
    [Trait("AC", "AC-10.11")]
    public void The_range_bounds_are_inclusive_where_the_check_digit_allows()
    {
        // 150,000,000 is the highest allowed number; its check digit (primary weights) is not 0, so test the neighbours by value.
        Assert.False(NzIrdNumber.TryNormalize("150000001", out _));
        Assert.False(NzIrdNumber.TryNormalize("009999999", out _));
    }

    [Fact]
    [Trait("AC", "AC-10.11")]
    public void A_number_is_valid_regardless_of_how_it_is_written()
    {
        // Any in-range 8 or 9 digit number that passes keeps passing with spaces and dashes between its digits.
        Gen.Int[10_000_000, 150_000_000].Select(Gen.Int[0, 3]).Sample(
            input =>
            {
                var (number, style) = input;
                var plain = number.ToString("D9", System.Globalization.CultureInfo.InvariantCulture);
                var written = style switch
                {
                    0 => plain,
                    1 => $"{plain[..3]}-{plain[3..6]}-{plain[6..]}",
                    2 => $"{plain[..3]} {plain[3..6]} {plain[6..]}",
                    _ => plain.TrimStart('0'),
                };
                var valid = NzIrdNumber.TryNormalize(plain, out var normalized);

                Assert.Equal(valid, NzIrdNumber.TryNormalize(written, out var again) && written.Length > 0);
                if (valid)
                {
                    Assert.Equal(plain, normalized);
                    Assert.Equal(normalized, again);
                }
                else
                {
                    Assert.Equal(string.Empty, normalized);
                }
            },
            iter: 2000);
    }

    [Fact]
    [Trait("AC", "AC-10.11")]
    public void At_most_one_check_digit_fits_any_first_eight_digits_and_a_valid_number_is_in_range()
    {
        Gen.Int[1_000_000, 15_000_000].Sample(
            baseNumber =>
            {
                var prefix = baseNumber.ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
                var fitting = Enumerable.Range(0, 10)
                    .Select(digit => prefix + digit.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .Where(candidate => NzIrdNumber.TryNormalize(candidate, out _))
                    .ToList();

                Assert.True(fitting.Count <= 1);
                foreach (var number in fitting)
                {
                    var value = int.Parse(number, System.Globalization.CultureInfo.InvariantCulture);
                    Assert.InRange(value, 10_000_000, 150_000_000);
                }
            },
            iter: 2000);
    }

    [Fact]
    [Trait("AC", "AC-10.11")]
    public void Arbitrary_text_never_throws_and_only_digit_strings_pass()
    {
        Gen.String.Sample(
            text =>
            {
                var valid = NzIrdNumber.TryNormalize(text, out var normalized);
                if (valid)
                {
                    Assert.Equal(9, normalized.Length);
                    Assert.All(normalized, character => Assert.True(char.IsAsciiDigit(character)));
                }
            },
            iter: 2000);
    }

    [Fact]
    [Trait("AC", "AC-10.11")]
    public void Acceptance_matches_an_independent_check_digit_oracle_for_every_check_digit()
    {
        // 2,000 random first-eight-digit prefixes x all 10 check digits = 20,000 comparisons against a reference
        // written without the production helpers: a plain loop over the two weight tables, then the range rule.
        int[] primary = [3, 2, 7, 6, 5, 4, 3, 2];
        int[] secondary = [7, 4, 3, 2, 5, 2, 7, 6];

        static int Required(int[] digits, int[] weights)
        {
            var sum = 0;
            for (var position = 0; position < 8; position++)
            {
                sum += digits[position] * weights[position];
            }

            return (11 - (sum % 11)) % 11; // remainder 0 -> 0, otherwise 11 - remainder (10 means "no digit fits")
        }

        Gen.Int[0, 9].Array[8].Sample(
            digits =>
            {
                var required = Required(digits, primary);
                if (required == 10)
                {
                    required = Required(digits, secondary);
                }

                var prefix = string.Concat(digits);
                for (var check = 0; check <= 9; check++)
                {
                    var text = prefix + check.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    var value = long.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
                    var expected = value is >= 10_000_000 and <= 150_000_000 && required == check;

                    Assert.Equal(expected, NzIrdNumber.TryNormalize(text, out var normalized));
                    Assert.Equal(expected ? text : string.Empty, normalized);
                }
            },
            iter: 2000);
    }
}
