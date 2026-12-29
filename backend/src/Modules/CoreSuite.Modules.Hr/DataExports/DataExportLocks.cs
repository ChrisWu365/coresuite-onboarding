using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.DataExports;

internal static class DataExportLocks
{
    public static async Task<DataExport?> LockDataExportAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        (await db.DataExports.FromSql($"SELECT * FROM hr.data_exports WHERE id = {id} AND tenant_id = {db.RequiredTenantId()} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();

    /// <summary>The exports of the company that have not ended.</summary>
    public static Task<List<DataExport>> LockOpenDataExportsAsync(this HrDbContext db, CancellationToken ct) =>
        db.DataExports
            .FromSql($"SELECT * FROM hr.data_exports WHERE status IN ('Prepared', 'Running') AND tenant_id = {db.RequiredTenantId()} ORDER BY id FOR UPDATE")
            .ToListAsync(ct);
}
