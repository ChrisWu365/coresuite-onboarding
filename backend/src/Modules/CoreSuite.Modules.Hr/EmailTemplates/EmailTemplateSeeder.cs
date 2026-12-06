using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.EmailTemplates;

internal static class EmailTemplateSeeder
{
    private const string Actor = "system";

    /// <summary>
    /// Inserts the templates that do not exist yet with their predefined wording, never touching an edited row. A second
    /// instance starting at the same moment inserts nothing: the unique key makes <c>ON CONFLICT DO NOTHING</c> skip it.
    /// </summary>
    public static async Task SeedAsync(HrDbContext db, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var definition in EmailTemplateCatalog.All)
        {
            var id = Guid.CreateVersion7();
            var key = definition.Key.ToString();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO hr.email_templates (id, key, subject, body, created_at, created_by, updated_at, updated_by)
                VALUES ({id}, {key}, {definition.Subject}, {definition.Body}, {now}, {Actor}, {now}, {Actor})
                ON CONFLICT (key) DO NOTHING
                """,
                ct);
        }
    }
}
