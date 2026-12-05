using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using Microsoft.EntityFrameworkCore.Storage;

namespace CoreSuite.Modules.Hr.Features.Contracts;

internal static class ContractExpiry
{
    /// <summary>
    /// Lazy expiry on write (there is no background job): when the locked <paramref name="contract"/> is <c>Sent</c> and
    /// past its sign-by date, records <c>Expired</c> with its audit row and commits that, so the refusal that follows
    /// does not roll the fact back. Returns true when it did, and the caller then answers 409.
    /// </summary>
    public static async Task<bool> ExpireIfLapsedAsync(
        this HrDbContext db, Contract contract, IDbContextTransaction transaction, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var today = WorkCalendar.Today(now);
        if (!contract.NeedsExpiry(today))
        {
            return false;
        }

        var from = contract.Status;
        contract.Expire(today);
        db.AddContractTransition(contract, ContractAuditActions.Expired, from, actor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }
}
