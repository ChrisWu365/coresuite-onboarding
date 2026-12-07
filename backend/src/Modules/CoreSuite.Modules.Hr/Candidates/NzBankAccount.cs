namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// A New Zealand bank account number: bank (2), branch (4), account (7) and suffix (2 or 3) digits, written with
/// dashes, spaces or nothing between the parts. Only the shape is checked (no per-bank check digit). The frontend
/// mirrors this in <c>features/hr/portal/bank-account.ts</c>.
/// </summary>
public static class NzBankAccount
{
    public const string InvalidMessage = "Enter the account as 12-3456-7890123-00.";

    /// <summary>True and the form <c>BB-BBBB-AAAAAAA-SSS</c> (suffix padded to three digits) for a well-formed number.</summary>
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        var text = (input ?? string.Empty).Trim();
        var parts = text.Any(character => character is '-' or ' ') ? text.Split('-', ' ') : Unseparated(text);
        if (parts is not [{ Length: 2 } bank, { Length: 4 } branch, { Length: 7 } account, { Length: 2 or 3 } suffix]
            || !parts.All(part => part.All(char.IsAsciiDigit)))
        {
            return false;
        }

        normalized = $"{bank}-{branch}-{account}-{suffix.PadLeft(3, '0')}";
        return true;
    }

    private static string[] Unseparated(string text) =>
        text.Length is 15 or 16 ? [text[..2], text[2..6], text[6..13], text[13..]] : [];
}
