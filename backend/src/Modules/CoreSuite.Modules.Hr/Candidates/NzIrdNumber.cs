using System.Globalization;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// A New Zealand IRD number: 8 or 9 digits (spaces and dashes allowed), between 10-000-000 and 150-000-000, whose last
/// digit is the mod-11 check digit of the first eight digits of its 9-digit (zero padded) form. The frontend mirrors
/// this in <c>features/hr/portal/ird-number.ts</c>.
/// </summary>
public static class NzIrdNumber
{
    public const string InvalidMessage = "This is not a valid IRD number.";

    private const int Minimum = 10_000_000;
    private const int Maximum = 150_000_000;

    private static readonly int[] PrimaryWeights = [3, 2, 7, 6, 5, 4, 3, 2];
    private static readonly int[] SecondaryWeights = [7, 4, 3, 2, 5, 2, 7, 6];

    /// <summary>True and the 9-digit form when <paramref name="input"/> is a valid IRD number.</summary>
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        var digits = (input ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        if (digits.Length is not (8 or 9) || !digits.All(char.IsAsciiDigit))
        {
            return false;
        }

        var padded = digits.PadLeft(9, '0');
        var number = int.Parse(padded, CultureInfo.InvariantCulture);
        if (number is < Minimum or > Maximum || CheckDigit(padded) != padded[8] - '0')
        {
            return false;
        }

        normalized = padded;
        return true;
    }

    /// <summary>The check digit the first eight digits of <paramref name="padded"/> require, or -1 when none exists.</summary>
    private static int CheckDigit(string padded)
    {
        var digit = Remainder(padded, PrimaryWeights);
        if (digit != 10)
        {
            return digit;
        }

        digit = Remainder(padded, SecondaryWeights);
        return digit == 10 ? -1 : digit;
    }

    // Remainder 0 gives check digit 0, otherwise 11 - remainder (which can be 10: no digit fits).
    private static int Remainder(string padded, int[] weights)
    {
        var sum = 0;
        for (var i = 0; i < weights.Length; i++)
        {
            sum += (padded[i] - '0') * weights[i];
        }

        var remainder = sum % 11;
        return remainder == 0 ? 0 : 11 - remainder;
    }
}
