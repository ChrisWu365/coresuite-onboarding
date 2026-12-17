using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>The tenant of a saved row cannot be changed, whatever table it is in (AC-29.39).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantImmutableTests(ApiFactory factory)
{
    // sites has the alternate key (tenant_id, id), so EF itself refuses to change a key. The other two have none: only Finbuckle's
    // check on save stops the change there, which is what a table added later without the key relies on.
    [Theory]
    [Trait("AC", "AC-29.39")]
    [InlineData("sites")]
    [InlineData("email_templates")]
    [InlineData("audit_logs")]
    public async Task The_tenant_of_a_saved_row_cannot_be_changed_and_the_row_stays_as_it_was(string table)
    {
        var (a, b) = await factory.TwoTenantsAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.TenantDb(a.TenantId);
        object row = table switch
        {
            "sites" => await db.Sites.FirstAsync(site => site.Id == a.SiteId),
            "email_templates" => await db.EmailTemplates.FirstAsync(),
            _ => await db.AuditLogs.FirstAsync(),
        };
        var entry = db.Entry(row);
        var id = (Guid)entry.Property("Id").CurrentValue!;

        var thrown = await Assert.ThrowsAnyAsync<Exception>(() =>
        {
            entry.Property("TenantId").CurrentValue = b.TenantId;
            return db.SaveChangesAsync();
        });

        // An exact type, so a failure of another kind (a lost connection, a constraint) cannot pass for the rule.
        Assert.Equal(table == "sites" ? typeof(InvalidOperationException) : typeof(MultiTenantException), thrown.GetType());
        await using var check = factory.Services.CreateAsyncScope();
        var after = check.TenantDb(a.TenantId).Database;
        var tenant = table switch
        {
            "sites" => await after.SqlQuery<string>($"""SELECT tenant_id AS "Value" FROM hr.sites WHERE id = {id}""").SingleAsync(),
            "email_templates" => await after.SqlQuery<string>($"""SELECT tenant_id AS "Value" FROM hr.email_templates WHERE id = {id}""").SingleAsync(),
            _ => await after.SqlQuery<string>($"""SELECT tenant_id AS "Value" FROM hr.audit_logs WHERE id = {id}""").SingleAsync(),
        };
        Assert.Equal(a.TenantId, tenant);
    }
}
