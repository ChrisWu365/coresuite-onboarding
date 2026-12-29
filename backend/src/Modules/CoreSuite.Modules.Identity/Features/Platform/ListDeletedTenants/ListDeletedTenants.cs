using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform.ListDeletedTenants;

/// <summary>How many rows of one kind were deleted.</summary>
/// <param name="Name">The table, as <c>schema.table</c>.</param>
/// <param name="Count">The number of rows.</param>
public sealed record DeletedRowCount(string Name, long Count);

/// <summary>The proof that a company was deleted. It holds no name, person or address.</summary>
/// <param name="Id">The id of the deletion.</param>
/// <param name="TenantId">The id the company had.</param>
/// <param name="Reason">Why, from a fixed list.</param>
/// <param name="RequestedAt">When it was asked for.</param>
/// <param name="RequestedBy">The account id of the administrator who asked.</param>
/// <param name="DeletedAt">When the company's rows were deleted.</param>
/// <param name="Status"><c>DeletingFiles</c> while files are left, then <c>Completed</c>.</param>
/// <param name="RowCounts">Deleted rows per kind of data.</param>
/// <param name="FileCount">How many files the company had.</param>
/// <param name="FilesLeft">How many of them are still to be deleted.</param>
public sealed record DeletedTenant(
    Guid Id,
    string TenantId,
    TenantDeletionReason Reason,
    DateTimeOffset RequestedAt,
    Guid RequestedBy,
    DateTimeOffset DeletedAt,
    TenantDeletionStatus Status,
    IReadOnlyList<DeletedRowCount> RowCounts,
    int FileCount,
    int FilesLeft);

/// <summary>The proofs, newest first: requests whose rows are gone (AC-60.18). The files left are counted only while some are.</summary>
public sealed class ListDeletedTenantsHandler(IdentityDbContext db, ITenantDataEraser eraser)
{
    public async Task<IReadOnlyList<DeletedTenant>> HandleAsync(CancellationToken ct)
    {
        var deletions = await db.TenantDeletions.AsNoTracking()
            .Where(row => row.Status == TenantDeletionStatus.DeletingFiles || row.Status == TenantDeletionStatus.Completed)
            .OrderByDescending(row => row.RowsDeletedAt).ThenByDescending(row => row.Id)
            .ToListAsync(ct);
        var list = new List<DeletedTenant>(deletions.Count);
        foreach (var row in deletions)
        {
            var left = row.Status == TenantDeletionStatus.DeletingFiles ? await eraser.CountFilesAsync(row.TenantId, ct) : 0;
            var counts = (row.RowCounts ?? new Dictionary<string, long>())
                .OrderBy(count => count.Key, StringComparer.Ordinal).Select(count => new DeletedRowCount(count.Key, count.Value));
            list.Add(new DeletedTenant(
                row.Id, row.TenantId, row.Reason, row.RequestedAt, row.RequestedBy, row.RowsDeletedAt.GetValueOrDefault(), row.Status,
                [.. counts], row.FileCount.GetValueOrDefault(), left));
        }

        return list;
    }
}
