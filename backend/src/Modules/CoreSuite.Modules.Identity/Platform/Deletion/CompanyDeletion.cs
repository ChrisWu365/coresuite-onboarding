using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>
/// Deletes the rows of one due company in one transaction on one connection (AC-60.10, AC-60.11): lock the company, ask again, the
/// HR function, the Identity function, the numbers. This is the only place that calls the pair. Then the notice to the former members.
/// </summary>
public sealed class CompanyDeletion(
    IdentityDbContext db, ITenantDataEraser eraser, DeletedCompanyList list, AccountEmailChannel emails, TimeProvider time)
{
    public Task<IReadOnlyList<DeletionProof>> PrepareListAsync(CancellationToken ct) => list.PrepareAsync(() => ProofsAsync(ct), ct);

    /// <summary>The id of the deletion, or null when there is nothing to delete any more (deleted, cancelled or held meanwhile).</summary>
    public async Task<Guid?> DeleteAsync(string tenantId, CancellationToken ct)
    {
        // Before the transaction: with a list that cannot be read or written nothing is deleted (AC-60.20).
        var listed = await PrepareListAsync(ct);
        // A large company takes longer than a request may; the server's limit is set to match inside the transaction.
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SET LOCAL statement_timeout = '10min'", ct);
        var company = await db.LockCompanyForDeletionAsync(tenantId, ct);
        // Read after the lock: a cancellation that held it has committed by now.
        var deletion = company is null
            ? null
            : await db.TenantDeletions.SingleOrDefaultAsync(
                row => row.TenantId == tenantId && row.Status == TenantDeletionStatus.Scheduled, ct);
        var now = time.GetUtcNow();
        if (company is null || deletion is null || deletion.HeldAt is not null || deletion.DueAt > now)
        {
            return null;
        }

        var addresses = await db.MemberAddressesAsync(tenantId, ct);
        // A deadlock with a writer of the company (40P01, an export that starts) rolls all of this back like any other error: the
        // transaction is disposed without a commit, and the next round tries again.
        var hr = await eraser.EraseAsync(tenantId, transaction.GetDbTransaction(), ct);
        var identity = await db.Database
            .SqlQuery<DeletedRows>($"SELECT table_name AS \"Table\", row_count AS \"Count\" FROM identity.delete_due_tenant({tenantId})")
            .ToListAsync(ct);
        var counts = hr.RowCounts.Concat(identity.Select(row => KeyValuePair.Create(row.Table, row.Count))).ToDictionary();
        deletion.DeleteRows(counts, hr.FileCount, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);

        // Listed already means a repeat after a restore: they were told then. A stop here loses the notice, the addresses are gone.
        if (listed.All(line => line.Id != deletion.Id))
        {
            foreach (var address in addresses)
            {
                emails.Enqueue(AccountEmailTexts.CompanyDeleted(address, company.Name, tenantId));
            }
        }

        return deletion.Id;
    }

    private async Task<IReadOnlyList<DeletionProof>> ProofsAsync(CancellationToken ct)
    {
        var deletions = await db.TenantDeletions.AsNoTracking()
            .Where(row => row.Status == TenantDeletionStatus.DeletingFiles || row.Status == TenantDeletionStatus.Completed)
            .OrderBy(row => row.RowsDeletedAt).ToListAsync(ct);
        return [.. deletions.Select(deletion => deletion.ToProof())];
    }

    private sealed record DeletedRows(string Table, long Count);
}
