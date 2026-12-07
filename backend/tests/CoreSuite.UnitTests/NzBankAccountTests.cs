using CoreSuite.Modules.Hr.Candidates;
using CsCheck;

namespace CoreSuite.UnitTests;

/// <summary>The NZ bank account shape: 2-4-7-2/3 digits, any separator style, stored as BB-BBBB-AAAAAAA-SSS.</summary>
public class NzBankAccountTests
{
    private static Gen<string> Digits(int length) =>
        Gen.Int[0, (int)Math.Pow(10, length) - 1].Select(value => value.ToString($"D{length}", System.Globalization.CultureInfo.InvariantCulture));

    // A suffix of two or three digits.
    private static readonly Gen<string> Suffix = Gen.Bool.Select(Gen.Int[0, 999], (three, value) =>
        three ? value.ToString("D3", System.Globalization.CultureInfo.InvariantCulture) : (value % 100).ToString("D2", System.Globalization.CultureInfo.InvariantCulture));

    [Theory]
    [Trait("AC", "AC-10.14")]
    [InlineData("12-3456-7890123-00", "12-3456-7890123-000")]
    [InlineData("12-3456-7890123-000", "12-3456-7890123-000")]
    [InlineData("12 3456 7890123 00", "12-3456-7890123-000")]
    [InlineData("12 3456-7890123 99", "12-3456-7890123-099")]
    [InlineData("1234567890123000", "12-3456-7890123-000")]
    [InlineData("123456789012300", "12-3456-7890123-000")]
    [InlineData("  12-3456-7890123-01  ", "12-3456-7890123-001")]
    public void A_well_formed_number_is_normalised_with_the_suffix_padded_to_three_digits(string input, string expected)
    {
        Assert.True(NzBankAccount.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [Trait("AC", "AC-10.14")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("12-3456-7890123")] // no suffix
    [InlineData("12-3456-7890123-0")] // suffix of 1 digit
    [InlineData("12-3456-7890123-0000")] // suffix of 4 digits
    [InlineData("1-3456-7890123-00")]
    [InlineData("12-345-7890123-00")]
    [InlineData("12-3456-789012-00")]
    [InlineData("12--3456-7890123-00")]
    [InlineData("12-3456-7890123-0A")]
    [InlineData("12.3456.7890123.00")]
    [InlineData("12345678901234")] // 14 digits without separators
    [InlineData("12345678901234567")] // 17 digits without separators
    public void Any_other_shape_is_refused(string? input)
    {
        Assert.False(NzBankAccount.TryNormalize(input, out var normalized));
        Assert.Equal(string.Empty, normalized);
    }

    [Fact]
    [Trait("AC", "AC-10.14")]
    public void Every_well_formed_number_normalises_the_same_way_whatever_the_separators_and_the_result_is_stable()
    {
        Gen.Select(Digits(2), Digits(4), Digits(7), Suffix, Gen.Int[0, 2]).Sample(
            parts =>
            {
                var (bank, branch, account, suffix, style) = parts;
                var separator = style switch { 0 => "-", 1 => " ", _ => string.Empty };
                var written = string.Join(separator, bank, branch, account, suffix);
                var expected = $"{bank}-{branch}-{account}-{suffix.PadLeft(3, '0')}";

                Assert.True(NzBankAccount.TryNormalize(written, out var normalized));
                Assert.Equal(expected, normalized);
                Assert.True(NzBankAccount.TryNormalize(normalized, out var again));
                Assert.Equal(normalized, again);
            },
            iter: 2000);
    }

    [Fact]
    [Trait("AC", "AC-10.14")]
    public void A_value_with_a_letter_or_a_wrong_group_size_is_never_accepted()
    {
        Gen.Select(Digits(2), Digits(4), Digits(7), Digits(2), Gen.Int[0, 3]).Sample(
            parts =>
            {
                var (bank, branch, account, suffix, defect) = parts;
                var broken = defect switch
                {
                    0 => $"{bank}-{branch}-{account}-{suffix}X",
                    1 => $"{bank}-{branch[..3]}-{account}-{suffix}",
                    2 => $"{bank}-{branch}-{account}-",
                    _ => $"{bank}-{branch}-{account}-{suffix}-{suffix}",
                };

                Assert.False(NzBankAccount.TryNormalize(broken, out _));
            },
            iter: 2000);
    }
}
