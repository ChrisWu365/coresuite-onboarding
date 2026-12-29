using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>What kind of value a cell holds.</summary>
internal enum SheetCellKind
{
    Text,
    Number,
    IsoDate,
    Error,
}

/// <summary>A cell with content. <c>Number</c> is meaningful for <see cref="SheetCellKind.Number"/> only.</summary>
internal sealed record SheetCell(SheetCellKind Kind, string Text, double Number = 0);

/// <summary>A row with content, with the spreadsheet's own row number and its cells by 1-based column number.</summary>
internal sealed record SheetRow(int Number, IReadOnlyDictionary<int, SheetCell> Cells);

/// <summary>The rows with content of the sheet that is read. <c>Date1904</c> says which date system its serials use.</summary>
internal sealed record SheetContent(IReadOnlyList<SheetRow> Rows, bool Date1904);

/// <summary>Makes the text of a cell safe to store and compare.</summary>
internal static partial class CellText
{
    /// <summary>
    /// Decodes the <c>_xHHHH_</c> escapes of <c>.xlsx</c>, turns every run of white space and control characters into one space
    /// (a NUL must never reach PostgreSQL) and cuts the result at <see cref="WorkbookReader.MaxTextLength"/>, above every field
    /// limit: one long shared string can be used by thousands of cells.
    /// </summary>
    public static string Clean(string raw)
    {
        var decoded = Escape().Replace(raw, match => ((char)int.Parse(match.Groups[1].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
        var clean = new StringBuilder(Math.Min(decoded.Length, WorkbookReader.MaxTextLength));
        var space = false;
        foreach (var rune in decoded.EnumerateRunes())
        {
            // A surrogate without its partner is enumerated as U+FFFD.
            if (Rune.IsWhiteSpace(rune) || Rune.IsControl(rune))
            {
                space = clean.Length > 0;
                continue;
            }

            if (clean.Length + rune.Utf16SequenceLength + (space ? 1 : 0) > WorkbookReader.MaxTextLength)
            {
                break;
            }

            if (space)
            {
                clean.Append(' ');
                space = false;
            }

            clean.Append(rune.ToString());
        }

        return clean.ToString();
    }

    [GeneratedRegex("_x([0-9A-Fa-f]{4})_")]
    private static partial Regex Escape();
}
