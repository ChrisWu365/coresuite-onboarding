using System.Data.Common;

namespace CoreSuite.SharedKernel;

/// <summary>What the erasing of a company's data removed: the rows per table (<c>schema.table</c>) and the number of files still to be deleted.</summary>
public sealed record TenantErasure(IReadOnlyDictionary<string, long> RowCounts, int FileCount);

/// <summary>
/// Deletes what a module holds of a company that is due (slice 60), implemented by the module that holds the data (Hr).
/// </summary>
public interface ITenantDataEraser
{
    /// <summary>
    /// Deletes the company's rows on the caller's open transaction and its connection, and lists its files for
    /// <see cref="DeleteFilesAsync"/>. The database refuses a company that is not due.
    /// </summary>
    Task<TenantErasure> EraseAsync(string tenantId, DbTransaction transaction, CancellationToken cancellationToken);

    /// <summary>Deletes the listed files of the company. A file that cannot be deleted stays listed.</summary>
    Task DeleteFilesAsync(string tenantId, CancellationToken cancellationToken);

    /// <summary>How many listed files of the company are left.</summary>
    Task<int> CountFilesAsync(string tenantId, CancellationToken cancellationToken);
}
