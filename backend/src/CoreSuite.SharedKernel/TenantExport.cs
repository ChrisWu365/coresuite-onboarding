namespace CoreSuite.SharedKernel;

/// <summary>A value that is JSON already: nested as it is in the JSON files, its text in the CSV files.</summary>
public sealed record ExportJson(string Text);

/// <summary>
/// What the export holds of one table. Every column of <see cref="DbTable"/> is in <see cref="Columns"/> or in
/// <see cref="LeftOut"/> with its reason (<c>tenant_id</c> is left out everywhere); a test compares both with the database, so a
/// new column cannot stay out of the export by accident (AC-51.9).
/// </summary>
/// <param name="Name">The file name in the export.</param>
/// <param name="DbTable">The table of the module's schema the rows come from.</param>
/// <param name="Description">What the table is, for the README.</param>
/// <param name="Columns">The exported columns by their database names.</param>
public sealed record ExportTableSpec(string Name, string DbTable, string Description, IReadOnlyList<string> Columns)
{
    public IReadOnlyDictionary<string, string> LeftOut { get; init; } = new Dictionary<string, string>();

    /// <summary>Columns of the export that are worked out, not stored in this table.</summary>
    public IReadOnlyList<string> Derived { get; init; } = [];

    public IReadOnlyList<string> Header => [.. Columns, .. Derived];
}

/// <summary>One table of the export with its rows, in the order of <see cref="ExportTableSpec.Header"/>.</summary>
public sealed record ExportTable(ExportTableSpec Spec, Func<CancellationToken, IAsyncEnumerable<object?[]>> Rows);

/// <summary>A module outside the exporting one hands over its tables.</summary>
public interface ITenantExportSource
{
    /// <summary>What the module leaves out beyond single columns, a line each for the README.</summary>
    IReadOnlyList<string> LeftOut { get; }

    Task<IReadOnlyList<ExportTable>> TablesAsync(string tenantId, CancellationToken ct);
}
