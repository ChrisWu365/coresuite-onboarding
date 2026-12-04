using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Contracts;

/// <summary>
/// Loads a contract for a change and locks its row (<c>SELECT … FOR UPDATE</c>) until the caller's transaction ends,
/// so two actions on one contract (send and cancel, two cancels) run one after the other and the second sees the
/// first one's status. Lock order: employee, then contract. Call inside a transaction.
/// </summary>
internal static class ContractLocks
{
    public static async Task<Contract?> LockContractByIdAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.Contracts.FromSql($"SELECT * FROM hr.contracts WHERE id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
}
