using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class BulkSiteTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-53.14")]
    public async Task The_check_names_who_is_left_out_saves_nothing_and_the_action_does_the_same()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var site = await company.Admin.NewSiteAsync();
        var ids = await factory.PeopleAsync(
            new Person("Cara Ready"), new Person("Abe Left", LifecycleStatus.Inactive),
            new Person("Ben Later", StartDate: NzToday().AddDays(30)), new Person("Dee There"), new Person("Eve Lapsed"));
        await AssignOkAsync(company.Admin, ids[3], site.Id);
        await AssignOkAsync(company.Admin, ids[4], site.Id);
        // A scheduled end that has passed while the row is still open.
        var yesterday = NzToday().AddDays(-1);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.employee_sites SET end_date = {yesterday} WHERE employee_id = {ids[4]}"));
        var unknown = Guid.NewGuid();
        Guid[] asked = [.. ids, unknown, ids[0]];
        var before = await RowsAsync();

        var check = await company.Admin.BulkOkAsync(SiteUrl, SiteBody(asked, site.Id, validateOnly: true));

        Assert.Equal(before, await RowsAsync());
        Assert.Equal(
            [(ids[1], BulkOutcome.HasLeft), (ids[2], BulkOutcome.StartsLater), (ids[0], BulkOutcome.Done),
                (ids[3], BulkOutcome.AlreadyAssigned), (ids[4], BulkOutcome.Done), (unknown, BulkOutcome.NotFound)],
            check.Outcomes());
        Assert.Null(check.People[^1].FullName);
        Assert.Equal((2, 0), (check.DoneCount, check.EmailCount));

        var done = await company.Admin.BulkOkAsync(SiteUrl, SiteBody(asked, site.Id, validateOnly: false));

        Assert.Equal(check.Outcomes(), done.Outcomes());
        var lapsed = await factory.AssignmentsOfAsync(ids[4]);
        Assert.Equal([false, true], lapsed.Select(row => row.IsActive));
        Assert.Empty(await factory.JobsOfAsync(ids[0]));

        var again = await company.Admin.BulkOkAsync(SiteUrl, SiteBody(asked, site.Id, validateOnly: false));

        Assert.Equal(0, again.DoneCount);
        Assert.Single(await factory.AssignmentsOfAsync(ids[0]));
    }

    [Fact]
    [Trait("AC", "AC-53.14")]
    public async Task A_bulk_assignment_leaves_the_same_history_and_stamps_as_a_single_one()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var site = await company.Admin.NewSiteAsync();
        var ids = await factory.PeopleAsync(new Person("Single"), new Person("Many"));
        var single = await company.Admin.PostAsJsonAsync(SitesUrl(ids[0]), new { siteId = site.Id, roleAtSite = "Cook", startDate = NzToday() });
        Assert.Equal(HttpStatusCode.Created, single.StatusCode);

        await company.Admin.BulkOkAsync(SiteUrl, SiteBody([ids[1]], site.Id, validateOnly: false));

        var rows = new[] { Assert.Single(await factory.AssignmentsOfAsync(ids[0])), Assert.Single(await factory.AssignmentsOfAsync(ids[1])) };
        Assert.Equal((rows[0].RoleAtSite, rows[0].StartDate, rows[0].CreatedBy, rows[0].UpdatedBy), (rows[1].RoleAtSite, rows[1].StartDate, rows[1].CreatedBy, rows[1].UpdatedBy));
        Assert.NotNull(rows[1].CreatedBy);
        Assert.Equal(rows[1].CreatedAt, rows[1].UpdatedAt);
        var history = await factory.QueryAsync(db => db.AuditLogs.AsNoTracking().Where(log => ids.Contains(log.EntityId) && log.Action == "SiteAssigned")
            .Select(log => new { log.EntityType, log.Action, log.Reason, log.Actor, log.FromStatus, log.ToStatus }).ToListAsync());
        Assert.Equal(2, history.Count);
        Assert.Equal(history[0], history[1]);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.NotFound)]
    [InlineData(true, HttpStatusCode.Conflict)]
    [Trait("AC", "AC-53.14")]
    public async Task An_unknown_or_deactivated_site_saves_nobody(bool deactivated, HttpStatusCode expected)
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var siteId = deactivated ? (await company.Admin.NewSiteAsync(active: false)).Id : Guid.NewGuid();
        var ids = await factory.PeopleAsync(new Person("Nobody Saved"));
        foreach (var validateOnly in new[] { true, false })
        {
            using var response = await company.Admin.PostAsJsonAsync(SiteUrl, SiteBody(ids, siteId, validateOnly));

            Assert.Equal(expected, response.StatusCode);
        }

        Assert.Empty(await factory.AssignmentsOfAsync(ids[0]));
    }

    [Fact]
    [Trait("AC", "AC-53.10")]
    public async Task People_and_sites_of_another_company_are_like_unknown_ones_and_stay_as_they_were()
    {
        using var other = await factory.CompanyAsync();
        using var otherScope = other.Enter();
        var foreign = await factory.PeopleAsync(new Person("Other Company"));
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var site = await company.Admin.NewSiteAsync();

        var result = await company.Admin.BulkOkAsync(SiteUrl, SiteBody(foreign, site.Id, validateOnly: false));

        var person = Assert.Single(result.People);
        Assert.Equal((BulkOutcome.NotFound, null), (person.Outcome, person.FullName));
        using (TenantScopeKit.Working(other.Tenant))
        {
            Assert.Empty(await factory.AssignmentsOfAsync(foreign[0]));
        }
    }

    [Fact]
    [Trait("AC", "AC-53.6")]
    public async Task None_or_more_than_500_people_and_none_or_more_than_20_documents_are_400()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var many = Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()).ToArray();
        Guid[] one = [Guid.NewGuid()];
        (string Url, object Body, string Field)[] cases =
        [
            (SiteUrl, SiteBody([], Guid.NewGuid(), true), "employeeIds"),
            (SiteUrl, SiteBody(many, Guid.NewGuid(), true), "employeeIds"),
            (LinksUrl, LinksBody(many, true), "employeeIds"),
            (DocumentsUrl, DocumentsBody(one, [], true), "hsDocumentIds"),
            (DocumentsUrl, DocumentsBody(one, [.. many.Take(21)], true), "hsDocumentIds"),
        ];
        foreach (var (url, body, field) in cases)
        {
            using var response = await company.Admin.PostAsJsonAsync(url, body);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.NotNull(await ErrorAsync(response, field));
        }

        var limit = await company.Admin.BulkOkAsync(LinksUrl, LinksBody([.. many.Take(500), many[0]], true));

        Assert.Equal(500, limit.People.Count);
    }

    private Task<int> RowsAsync() => factory.QueryAsync(async db =>
        await db.EmployeeSites.CountAsync() + await db.EmployeeSites.CountAsync(row => row.IsActive) + await db.AuditLogs.CountAsync());
}
