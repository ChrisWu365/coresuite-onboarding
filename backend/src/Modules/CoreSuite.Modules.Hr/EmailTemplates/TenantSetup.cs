using System.Data.Common;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>
/// Gives a new tenant its predefined email templates, inside the transaction that creates the tenant (slice 34, AC-34.5, AC-34.7).
/// The statements run as the application's own role: <c>app.tenant_id</c> is set for that transaction only (<c>set_config(..., true)</c>),
/// which is what the row-level security policy of <c>hr.email_templates</c> checks, and it ends with the transaction, so the pooled
/// connection never carries the new tenant to its next use.
/// <c>app.site_access</c> is set the same way: no member is behind this work, so it is not limited to sites (slice 55).
/// </summary>
internal sealed class TenantSetup(HrDbContext db) : ITenantSetup
{
    public async Task SeedAsync(string tenantId, DbTransaction transaction, CancellationToken cancellationToken)
    {
        // The context only lends its command pipeline: the connection and the transaction stay the caller's, which commits or rolls back.
        db.Database.SetDbConnection(transaction.Connection);
        await db.Database.UseTransactionAsync(transaction, cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT set_config('app.tenant_id', {tenantId}, true), set_config('app.site_access', 'all', true)", cancellationToken);
        await EmailTemplateSeeder.SeedAsync(db.Database, tenantId, cancellationToken);
    }
}
