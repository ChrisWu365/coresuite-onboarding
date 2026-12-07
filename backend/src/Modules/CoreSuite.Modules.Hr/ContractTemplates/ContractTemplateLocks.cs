using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.ContractTemplates;

/// <summary>
/// Loads a contract template for a change and locks its row (<c>SELECT … FOR UPDATE</c>) until the caller's
/// transaction ends, so two publishes (or a publish and a deactivation) run one after the other and the second sees
/// the first one's version and status. Call inside a transaction.
/// </summary>
internal static class ContractTemplateLocks
{
    public static async Task<ContractTemplate?> LockContractTemplateByIdAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.ContractTemplates.FromSql($"SELECT * FROM hr.contract_templates WHERE id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
}
