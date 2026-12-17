using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>
/// Loads one employee's acknowledgement row for a change and locks it (<c>SELECT … FOR UPDATE</c>) until the
/// caller's transaction ends, so two acknowledgements of the same row run one after the other and the second sees
/// <c>Acknowledged</c>. Call inside a transaction, after the employee's share lock.
/// </summary>
internal static class HsAcknowledgementLocks
{
    /// <summary>The row, or null when it does not exist or belongs to another employee.</summary>
    public static async Task<HsAcknowledgement?> LockHsAcknowledgementAsync(
        this HrDbContext db, Guid acknowledgementId, Guid employeeId, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.HsAcknowledgements.FromSql($"""
            SELECT * FROM hr.hs_acknowledgements WHERE tenant_id = {db.RequiredTenantId()} AND id = {acknowledgementId} AND employee_id = {employeeId} FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();
}
