using CoreSuite.Modules.Hr.Tenancy;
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
        (await db.ContractTemplates.FromSql($"SELECT * FROM hr.contract_templates WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// Loads a contract template and share-locks its row (<c>FOR SHARE</c>) until the caller's transaction ends: a
    /// deactivation or a publish (<c>FOR UPDATE</c>) waits, so the version an invite locks is the current one of a template
    /// that is still active when the candidate is stored. Concurrent invites do not block each other.
    /// </summary>
    public static async Task<ContractTemplate?> LockContractTemplateForUseAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        (await db.ContractTemplates.FromSql($"SELECT * FROM hr.contract_templates WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR SHARE").ToListAsync(ct)).SingleOrDefault();
}
