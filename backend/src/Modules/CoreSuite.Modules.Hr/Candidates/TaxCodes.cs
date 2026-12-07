namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>The IR330 tax codes an employee can give an employer. The frontend mirrors the list in <c>features/hr/portal/tax-codes.ts</c>.</summary>
public static class TaxCodes
{
    public const string InvalidMessage = "Choose a tax code from the list.";

    public static readonly IReadOnlyList<string> All =
    [
        "M", "ME", "M SL", "ME SL", "SB", "S", "SH", "ST", "SA", "SB SL", "S SL", "SH SL", "ST SL", "SA SL", "CAE", "EDW", "NSW", "STC", "WT",
    ];

    /// <summary>True and the list's spelling when <paramref name="input"/> is a code (case and extra spaces ignored).</summary>
    public static bool TryNormalize(string? input, out string normalized)
    {
        var candidate = string.Join(' ', (input ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
        normalized = All.FirstOrDefault(code => code == candidate) ?? string.Empty;
        return normalized.Length > 0;
    }
}
