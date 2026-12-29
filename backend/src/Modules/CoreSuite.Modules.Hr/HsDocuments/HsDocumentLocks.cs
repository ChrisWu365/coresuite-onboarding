using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>
/// Loads an H&amp;S document for a change and locks its row (<c>SELECT … FOR UPDATE</c>) until the caller's
/// transaction ends, so two publishes (or a publish and a deactivation) run one after the other and the second sees
/// the first one's version and status. Call inside a transaction.
/// </summary>
internal static class HsDocumentLocks
{
    /// <summary>Several documents at once, locked in id order so two such callers never deadlock.</summary>
    public static async Task<List<HsDocument>> LockHsDocumentsByIdAsync(this HrDbContext db, Guid[] ids, CancellationToken ct) =>
        await db.HsDocuments.FromSql($"SELECT * FROM hr.hs_documents WHERE tenant_id = {db.RequiredTenantId()} AND id = ANY({ids}) ORDER BY id FOR UPDATE")
            .ToListAsync(ct);

    public static async Task<HsDocument?> LockHsDocumentByIdAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.HsDocuments.FromSql($"SELECT * FROM hr.hs_documents WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
}
