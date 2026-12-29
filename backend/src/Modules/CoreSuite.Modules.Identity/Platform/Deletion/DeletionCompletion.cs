using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>
/// What follows the commit and can be repeated: the line in the list, the files, and when none is left the proof by email and
/// <see cref="TenantDeletionStatus.Completed"/>. A stop between the last two sends the email twice, not never (AC-60.13, AC-60.20).
/// </summary>
public sealed class DeletionCompletion(
    IdentityDbContext db, ITenantDataEraser eraser, DeletedCompanyList list, AccountEmailChannel emails, TimeProvider time)
{
    // Two rounds at once must not both complete one deletion; there is one application process.
    private static readonly SemaphoreSlim Completing = new(1, 1);

    public async Task FinishAsync(Guid deletionId, CancellationToken ct)
    {
        await Completing.WaitAsync(ct);
        try
        {
            var deletion = await db.TenantDeletions.SingleAsync(row => row.Id == deletionId, ct);
            if (deletion.Status != TenantDeletionStatus.DeletingFiles)
            {
                return;
            }

            var proof = deletion.ToProof();
            await list.AddAsync(proof, ct);
            await eraser.DeleteFilesAsync(deletion.TenantId, ct);
            if (await eraser.CountFilesAsync(deletion.TenantId, ct) > 0)
            {
                return;
            }

            var address = await db.Users.AsNoTracking()
                .Where(user => user.Id == deletion.RequestedBy).Select(user => user.Email).SingleOrDefaultAsync(ct);
            if (address is not null)
            {
                emails.Enqueue(AccountEmailTexts.CompanyDeletionProof(address, proof));
            }

            deletion.Complete(time.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            Completing.Release();
        }
    }
}
