using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What a request of one tenant can name, take and change of another tenant's data (AC-29.17 to AC-29.19, AC-29.35).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantIsolationWriteTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-29.17")]
    public async Task A_request_that_names_a_record_of_another_tenant_is_refused_as_if_it_did_not_exist_and_nothing_links_the_two()
    {
        var (a, b) = await factory.TwoTenantsAsync();

        using var site = await EmployeeSiteKit.AssignAsync(a.Admin, a.EmployeeId, EmployeeSiteKit.AssignBody(b.SiteId));
        using var missingSite = await EmployeeSiteKit.AssignAsync(a.Admin, a.EmployeeId, EmployeeSiteKit.AssignBody(Guid.NewGuid()));
        using var employees = await HsDocumentKit.AssignHsAsync(a.Admin, a.HsDocumentId, new { employeeIds = new[] { b.EmployeeId } });
        using var missingEmployees = await HsDocumentKit.AssignHsAsync(a.Admin, a.HsDocumentId, new { employeeIds = new[] { Guid.NewGuid() } });

        Assert.Equal(missingSite.StatusCode, site.StatusCode);
        Assert.Equal(TenantRoutes.WithoutTrace(await missingSite.Content.ReadAsStringAsync()), TenantRoutes.WithoutTrace(await site.Content.ReadAsStringAsync()));
        Assert.NotEqual(HttpStatusCode.Created, site.StatusCode);
        Assert.Equal(missingEmployees.StatusCode, employees.StatusCode);
        Assert.Equal(TenantRoutes.WithoutTrace(await missingEmployees.Content.ReadAsStringAsync()), TenantRoutes.WithoutTrace(await employees.Content.ReadAsStringAsync()));
        using (TenantScopeKit.Working(b.TenantId))
        {
            Assert.Empty(await factory.AcksOfAsync(a.HsDocumentId, b.EmployeeId));
        }

        Assert.DoesNotContain(await factory.AssignmentsOfAsync(a.EmployeeId), row => row.SiteId == b.SiteId);
    }

    [Fact]
    [Trait("AC", "AC-29.17")]
    public async Task An_invite_naming_a_contract_template_of_another_tenant_is_refused_like_an_unknown_one_and_creates_no_candidate()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var name = $"Invitee {Guid.NewGuid():N}";

        using var foreign = await InviteAsync(a.Admin, name, b.TemplateId);
        using var unknown = await InviteAsync(a.Admin, name, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(TenantRoutes.WithoutTrace(await unknown.Content.ReadAsStringAsync()), TenantRoutes.WithoutTrace(await foreign.Content.ReadAsStringAsync()));
        // Across tenants, by raw SQL: neither tenant may hold a candidate of either request.
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
        await connection.OpenAsync();
        await using var count = new NpgsqlCommand("SELECT count(*) FROM hr.candidates WHERE full_name = @name", connection);
        count.Parameters.AddWithValue("name", name);
        Assert.Equal(0L, (long)(await count.ExecuteScalarAsync())!);
    }

    private static Task<HttpResponseMessage> InviteAsync(HttpClient admin, string fullName, Guid contractTemplateId) =>
        admin.PostAsJsonAsync("/api/admin/candidates", new
        {
            fullName,
            email = CandidatesApiTests.UniqueEmail(),
            positionTitle = "Site Manager",
            payRate = 25.5m,
            startDate = CandidatesApiTests.FutureStartDate,
            requireReviewBeforeContract = false,
            contractTemplateId,
        });

    [Fact]
    [Trait("AC", "AC-29.17")]
    public async Task An_invite_uses_a_contract_template_of_its_own_tenant()
    {
        var (_, b) = await factory.TwoTenantsAsync();

        var link = await CandidatesApiTests.CreateAsync(b.Admin);

        using var working = TenantScopeKit.Working(b.TenantId);
        var tenants = await factory.QueryAsync(db => db.Database.SqlQuery<string>(
            $"""SELECT v.tenant_id AS "Value" FROM hr.candidates c JOIN hr.contract_template_versions v ON v.id = c.contract_template_version_id WHERE c.id = {link.Candidate.Id}""").ToListAsync());
        Assert.Equal([b.TenantId], tenants);
    }

    [Fact]
    [Trait("AC", "AC-29.18")]
    public async Task Site_names_and_template_titles_are_unique_per_tenant_and_a_duplicate_inside_one_is_still_409()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var title = $"Same title {Guid.NewGuid():N}";

        var siteNames = new[] { a, b }.Select(async tenant =>
            await (await tenant.Admin.GetAsync("/api/admin/sites")).Content.ReadAsStringAsync());
        Assert.All(await Task.WhenAll(siteNames), json => Assert.Contains(TwoTenants.SharedName, json, StringComparison.Ordinal));
        using var duplicateSite = await b.Admin.PostAsJsonAsync("/api/admin/sites", new { name = TwoTenants.SharedName.ToUpperInvariant(), address = "" });
        Assert.Equal(HttpStatusCode.Conflict, duplicateSite.StatusCode);

        using var first = await ContractTemplateKit.PostTemplateAsync(a.Admin, ContractTemplateKit.Docx(), title);
        using var second = await ContractTemplateKit.PostTemplateAsync(b.Admin, ContractTemplateKit.Docx(), title);
        using var duplicate = await ContractTemplateKit.PostTemplateAsync(b.Admin, ContractTemplateKit.Docx(), title.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.18")]
    [Trait("AC", "AC-29.35")]
    public async Task Each_tenant_has_its_own_email_templates_and_a_restart_adds_the_missing_ones_without_touching_an_edit()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var edited = await EmailTemplateKit.SaveOkAsync(b.Admin, EmailTemplateKey.Default, null, "Hello {{Name}}, edited by B.\n\n{{Content}}");
        var untouchedA = await EmailTemplateKit.GetOkAsync(a.Admin, EmailTemplateKey.Default);
        Assert.DoesNotContain("edited by B", untouchedA.Body, StringComparison.Ordinal);

        // A release that adds a template: the row is missing in B until the next start.
        var removed = Enum.GetValues<EmailTemplateKey>().First(key => key != EmailTemplateKey.Default);
        using (TenantScopeKit.Working(b.TenantId))
        {
            await factory.QueryAsync(db => db.EmailTemplates.Where(row => row.Key == removed).ExecuteDeleteAsync());
        }

        await factory.Services.InitializeHrModuleAsync();

        using var all = await b.Admin.GetAsync("/api/admin/email-templates");
        Assert.Contains(removed.ToString(), await all.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(edited.Body, (await EmailTemplateKit.GetOkAsync(b.Admin, EmailTemplateKey.Default)).Body);
        Assert.Equal(untouchedA.Body, (await EmailTemplateKit.GetOkAsync(a.Admin, EmailTemplateKey.Default)).Body);
    }

    [Fact]
    [Trait("AC", "AC-29.19")]
    public async Task A_person_employed_in_another_tenant_can_be_invited_and_edited_in_as_if_that_tenant_did_not_exist_but_not_twice_in_one()
    {
        var (a, b) = await factory.TwoTenantsAsync();

        var invited = await CandidatesApiTests.CreateAsync(a.Admin, b.EmployeeEmail);
        // The address of a second employee of B (an open candidate of A with B's first address would be a clash inside A).
        string otherEmail;
        using (TenantScopeKit.Working(b.TenantId))
        {
            otherEmail = (await factory.NewEmployeeAsync(b.Admin)).Email;
        }

        var colleague = await factory.NewEmployeeAsync(a.Admin);
        var edit = ValidUpdate();
        edit["email"] = otherEmail;
        using var edited = await PutAsync(a.Admin, colleague.Id, edit);

        Assert.NotEqual(Guid.Empty, invited.Candidate.Id);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        // Inside one tenant the rule of slice 26 is unchanged.
        using var again = await b.Admin.PostAsJsonAsync("/api/admin/candidates", new
        {
            fullName = "Jane Doe",
            email = b.EmployeeEmail,
            positionTitle = "Site Manager",
            payRate = 25.5m,
            startDate = CandidatesApiTests.FutureStartDate,
            requireReviewBeforeContract = false,
            sendEmail = false,
        });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }
}
