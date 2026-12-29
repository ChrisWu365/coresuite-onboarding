using System.Globalization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>One cell of the CSV files (RFC 4180).</summary>
public static class CsvCells
{
    // The characters a spreadsheet takes for the start of a formula, with their full-width forms (OWASP "CSV Injection").
    private const string FormulaStarts = "=+-@＝＋－＠\t\r\n";

    public static string Cell(object? value) => value switch
    {
        null => string.Empty,
        bool flag => flag ? "true" : "false",
        DateOnly day => day.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset time => time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        ExportJson json => Quoted(json.Text),
        string text => Quoted(Guarded(text)),
        Enum name => name.ToString(),
        IEnumerable<string> list => Quoted(Guarded(string.Join(' ', list))),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => Quoted(Guarded(value.ToString() ?? string.Empty)),
    };

    // Only text is changed: a negative number stays a number.
    private static string Guarded(string text)
    {
        var first = text.SkipWhile(character => char.IsWhiteSpace(character) && character is not ('\t' or '\r' or '\n')).FirstOrDefault();
        return first != default && FormulaStarts.Contains(first, StringComparison.Ordinal) ? "'" + text : text;
    }

    private static string Quoted(string text) =>
        text.AsSpan().IndexOfAny(",\"\r\n") < 0 ? text : $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
