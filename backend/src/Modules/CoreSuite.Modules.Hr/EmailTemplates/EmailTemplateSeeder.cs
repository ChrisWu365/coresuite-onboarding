using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CoreSuite.Modules.Hr.EmailTemplates;

internal static class EmailTemplateSeeder
{
    private const string Actor = "system";

    /// <summary>
    /// Inserts the templates that do not exist yet with their predefined wording, never touching an edited row. A second
    /// instance starting at the same moment inserts nothing: the unique key (per tenant) makes <c>ON CONFLICT DO NOTHING</c> skip it.
    /// The context's tenant gets the rows.
    /// </summary>
    public static Task SeedAsync(HrDbContext db, CancellationToken ct) => SeedAsync(db.Database, db.RequiredTenantId(), ct);

    /// <summary>The same for an explicit tenant, on whatever connection and transaction the facade already holds (a new tenant's creation).</summary>
    public static async Task SeedAsync(DatabaseFacade database, string tenantId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var definition in EmailTemplateCatalog.All)
        {
            var id = Guid.CreateVersion7();
            var key = definition.Key.ToString();
            await database.ExecuteSqlAsync(
                $"""
                INSERT INTO hr.email_templates (id, tenant_id, key, subject, body, created_at, created_by, updated_at, updated_by)
                VALUES ({id}, {tenantId}, {key}, {definition.Subject}, {definition.Body}, {now}, {Actor}, {now}, {Actor})
                ON CONFLICT (tenant_id, key) DO NOTHING
                """,
                ct);
        }
    }
}
