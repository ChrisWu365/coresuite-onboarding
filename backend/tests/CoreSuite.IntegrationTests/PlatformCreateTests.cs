using System.Data.Common;
using System.Net;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Creating a company (slice 34): what it starts with, what refuses it, and that a failure leaves nothing.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformCreateTests(ApiFactory factory)
{
    private sealed class FailingSetup : ITenantSetup
    {
        public Task SeedAsync(string tenantId, DbTransaction transaction, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The set-up stopped part way.");
    }

    /// <summary>Rows per <c>hr</c> table that belongs to the tenant, read as the owner (the application role would see none without the tenant set).</summary>
    private async Task<Dictionary<string, long>> HrRowsAsync(string tenantId)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        var tables = new List<string>();
        await using (var list = new NpgsqlCommand("SELECT table_name FROM information_schema.columns WHERE table_schema = 'hr' AND column_name = 'tenant_id'", connection))
        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var counts = new Dictionary<string, long>();
        foreach (var table in tables)
        {
            await using var count = new NpgsqlCommand($"SELECT count(*) FROM hr.\"{table}\" WHERE tenant_id = @id", connection);
            count.Parameters.AddWithValue("id", tenantId);
            counts[table] = (long)(await count.ExecuteScalarAsync())!;
        }

        return counts;
    }

    [Fact]
    [Trait("AC", "AC-34.5")]
    [Trait("AC", "AC-34.14")]
    public async Task A_new_company_has_the_three_system_roles_and_every_predefined_template_and_nothing_else()
    {
        var admin = await factory.PlatformAdminAsync();
        var name = NewName();

        var created = await CreateOkAsync(admin, name, "Active");

        Assert.Equal((name, TenantStatus.Active, true, null, 0), (created.Name, created.Status, created.HasAccess, created.ExpiresOn, created.ActiveMembers));
        Assert.Equal(OwnerKind.None, created.Owner.Kind);
        Assert.Equal([TenantStatus.PastDue, TenantStatus.Suspended], created.AllowedStatuses.Order());
        var stored = await factory.StoredAsync(created.Id);
        Assert.Equal(created.Version, stored.Version);
        Assert.Equal(Enum.GetValues<SystemRole>().Select(role => (SystemRole?)role).Order(), stored.Roles.Select(role => role.SystemKey).Order());
        Assert.Equal(0, await factory.InDbAsync(db => db.TenantMembers.CountAsync(member => member.TenantId == created.Id)));
        var rows = await HrRowsAsync(created.Id);
        Assert.Equal(EmailTemplateCatalog.All.Count(), rows["email_templates"]);
        Assert.All(rows.Where(row => row.Key != "email_templates"), row => Assert.Equal(0, row.Value));
        var entry = Assert.Single(await factory.PlatformHistoryAsync(created.Id));
        Assert.Equal(AuditAction.TenantCreated, entry.Action);
    }

    [Fact]
    [Trait("AC", "AC-34.12")]
    public async Task A_new_company_may_end_today_in_new_zealand()
    {
        var admin = await factory.PlatformAdminAsync();
        var today = NzCalendar.Today(DateTimeOffset.UtcNow);

        var created = await CreateOkAsync(admin, status: "Trial", expiresOn: Iso(today));

        Assert.Equal(today, created.ExpiresOn);
        Assert.True(created.HasAccess);
        Assert.Equal(NzCalendar.StartOfNextDay(today), (await factory.StoredAsync(created.Id)).ExpiresAt);
    }

    [Theory]
    [Trait("AC", "AC-34.6")]
    [InlineData("", "Trial", null, "name")]
    [InlineData("   ", "Trial", null, "name")]
    [InlineData("@taken", "Trial", null, "name")]
    [InlineData("@new", "Trial", "2000-01-01", "expiresOn")]
    [InlineData("@new", "Suspended", null, "status")]
    [InlineData("@new", "PastDue", null, "status")]
    public async Task A_refused_creation_names_the_field_and_creates_nothing(string name, string status, string? expiresOn, string field)
    {
        var admin = await factory.PlatformAdminAsync();
        var taken = await CreateOkAsync(admin, $"Taken {Guid.NewGuid():N}"[..20]);
        var sent = name == "@taken" ? taken.Name.ToUpperInvariant() : name == "@new" ? NewName() : name;
        var before = await factory.TenantCountAsync();

        using var response = await PostCreateAsync(admin, sent, status, expiresOn);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(field, await MembersKit.ErrorFieldAsync(response));
        Assert.Equal(before, await factory.TenantCountAsync());
    }

    [Fact]
    [Trait("AC", "AC-34.7")]
    public async Task A_failure_part_way_leaves_no_company_and_creating_it_again_succeeds()
    {
        var admin = await factory.PlatformAdminAsync();
        await using var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.RemoveAll<ITenantSetup>().AddScoped<ITenantSetup, FailingSetup>()));
        using var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization = admin.DefaultRequestHeaders.Authorization;
        var name = NewName();
        var before = await factory.TenantCountAsync();

        using var failed = await PostCreateAsync(client, name);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(before, await factory.TenantCountAsync());
        Assert.False(await factory.InDbAsync(db => db.Tenants.AnyAsync(tenant => tenant.Name == name)));
        Assert.Equal(0, await factory.InDbAsync(db => db.TenantRoles.CountAsync(role => !db.Tenants.Any(tenant => tenant.Id == role.TenantId))));
        var again = await CreateOkAsync(admin, name);
        Assert.Equal(name, again.Name);
    }

    [Fact]
    [Trait("AC", "AC-34.6")]
    public async Task Two_creations_of_one_name_at_the_same_moment_make_one_company()
    {
        var admin = await factory.PlatformAdminAsync();
        for (var round = 0; round < 3; round++)
        {
            var name = NewName();

            var answers = await Task.WhenAll(PostCreateAsync(admin, name), PostCreateAsync(admin, name.ToUpperInvariant()));

            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.BadRequest], answers.Select(answer => answer.StatusCode).Order());
            Assert.Equal(1, await factory.InDbAsync(db => db.Tenants.CountAsync(tenant => EF.Functions.ILike(tenant.Name, name))));
            Assert.Equal("name", await MembersKit.ErrorFieldAsync(answers.Single(answer => answer.StatusCode == HttpStatusCode.BadRequest)));
        }
    }
}
