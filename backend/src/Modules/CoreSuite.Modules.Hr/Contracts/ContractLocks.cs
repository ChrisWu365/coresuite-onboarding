using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Contracts;

/// <summary>
/// Loads a contract for a change and locks its row (<c>SELECT … FOR UPDATE</c>) until the caller's transaction ends,
/// so two actions on one contract (send and cancel, two cancels) run one after the other and the second sees the
/// first one's status. Lock order: employee, then contract. Call inside a transaction. Only an employee's contract is
/// found: a candidate's agreement has no employee to send it to and is not handled here.
/// </summary>
internal static class ContractLocks
{
    public static async Task<Contract?> LockContractByIdAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.Contracts.FromSql($"SELECT * FROM hr.contracts WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} AND employee_id IS NOT NULL FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// The agreements of a candidate that no employee holds yet, locked for the activation. Lock order: candidate,
    /// then contract. Call inside a transaction, after the candidate row is locked.
    /// </summary>
    public static async Task<List<Contract>> LockUnassignedContractsOfCandidateAsync(this HrDbContext db, Guid candidateId, CancellationToken ct) =>
        await db.Contracts.FromSql($"SELECT * FROM hr.contracts WHERE tenant_id = {db.RequiredTenantId()} AND candidate_id = {candidateId} AND employee_id IS NULL FOR UPDATE").ToListAsync(ct);
}
