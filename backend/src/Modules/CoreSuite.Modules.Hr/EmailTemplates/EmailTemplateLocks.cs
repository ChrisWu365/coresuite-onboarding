using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>
/// Locks a template row until the caller's transaction ends, so a save and a reset of the same template run one
/// after the other and the second sees what the first did. Call inside a transaction.
/// </summary>
internal static class EmailTemplateLocks
{
    /// <summary>
    /// Exclusive (<c>FOR UPDATE</c>): the template is about to change. <c>xmin</c> is selected by name because
    /// <c>SELECT *</c> leaves out system columns, and the version check needs it.
    /// </summary>
    public static async Task<EmailTemplate?> LockEmailTemplateAsync(this HrDbContext db, EmailTemplateKey key, CancellationToken ct)
    {
        var name = key.ToString();
        return (await db.EmailTemplates.FromSql($"SELECT *, xmin FROM hr.email_templates WHERE tenant_id = {db.RequiredTenantId()} AND key = {name} FOR UPDATE").ToListAsync(ct))
            .SingleOrDefault();
    }
}
