using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.Sites.ListSiteAssignments;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Reading assignments from the site side and from the employee side.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteAssignmentsListTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static string AssignmentsUrl(Guid siteId) => $"/api/admin/sites/{siteId}/assignments";

    private static async Task<List<SiteAssignmentResponse>> ListAsync(HttpClient client, Guid siteId) =>
        (await client.GetFromJsonAsync<List<SiteAssignmentResponse>>(AssignmentsUrl(siteId)))!;

    private static async Task<List<EmployeeSummary>> EmployeesAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<List<EmployeeSummary>>($"{EmployeesUrl}{query}"))!;

    [Fact]
    public async Task Unauthenticated_requests_return_401()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(AssignmentsUrl(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_user_without_the_admin_role_gets_403()
    {
        using var client = await factory.CreateStaffClientAsync();

        using var response = await client.GetAsync(AssignmentsUrl(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_site_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await admin.GetAsync(AssignmentsUrl(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_site_without_assignments_returns_an_empty_list()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();

        Assert.Empty(await ListAsync(admin, site.Id));
    }

    [Fact]
    public async Task The_site_lists_decrypted_employee_details_active_first_then_ended_each_newest_start_first()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        var ended = await factory.NewEmployeeAsync(admin);
        var activeOld = await factory.NewEmployeeAsync(admin);
        var activeNew = await factory.NewEmployeeAsync(admin);
        var endedLater = await factory.NewEmployeeAsync(admin);
        var endedRow = await AssignOkAsync(admin, ended.Id, site.Id, "2025-01-10");
        var activeOldRow = await AssignOkAsync(admin, activeOld.Id, site.Id, "2025-02-01");
        var activeNewRow = await AssignOkAsync(admin, activeNew.Id, site.Id, "2025-05-01");
        var endedLaterRow = await AssignOkAsync(admin, endedLater.Id, site.Id, "2025-03-01");
        (await EndAsync(admin, ended.Id, endedRow.Id, "2025-06-01")).Dispose();
        (await EndAsync(admin, endedLater.Id, endedLaterRow.Id, "2025-06-01")).Dispose();

        var rows = await ListAsync(admin, site.Id);

        Assert.Equal([activeNewRow.Id, activeOldRow.Id, endedLaterRow.Id, endedRow.Id], rows.Select(row => row.Id));
        var first = rows[0];
        Assert.Equal(activeNew.Id, first.EmployeeId);
        Assert.Equal(activeNew.FullName, first.EmployeeName);
        Assert.Equal("Site Manager", first.PositionTitle);
        Assert.Equal("Cook", first.RoleAtSite);
        Assert.Equal(new DateOnly(2025, 5, 1), first.StartDate);
        Assert.Null(first.EndDate);
        Assert.True(first.IsActive);
        Assert.False(rows[3].IsActive);
        Assert.Equal(new DateOnly(2025, 6, 1), rows[3].EndDate);
    }

    [Fact]
    public async Task The_site_filter_finds_employees_with_an_active_assignment_and_combines_with_the_lifecycle_filter()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        // Rows from before Slice 17 are the onboarding ones: nothing creates an employee in that status any more.
        var inside = await factory.NewLegacyEmployeeAsync(admin);
        var outside = await factory.NewLegacyEmployeeAsync(admin);
        await AssignOkAsync(admin, inside.Id, site.Id);

        var bySite = await EmployeesAsync(admin, $"?siteId={site.Id}");
        var combined = await EmployeesAsync(admin, $"?siteId={site.Id}&lifecycleStatus=OnboardingInProgress");
        var otherStatus = await EmployeesAsync(admin, $"?siteId={site.Id}&lifecycleStatus=Active");

        Assert.Equal([inside.Id], bySite.Select(row => row.Id));
        Assert.Equal([inside.Id], combined.Select(row => row.Id));
        Assert.Empty(otherStatus);
        Assert.DoesNotContain(bySite, row => row.Id == outside.Id);
    }

    [Fact]
    public async Task An_unknown_site_filter_returns_an_empty_list()
    {
        using var admin = await AdminAsync();
        await factory.NewEmployeeAsync(admin);

        Assert.Empty(await EmployeesAsync(admin, $"?siteId={Guid.NewGuid()}"));
    }

    [Fact]
    public async Task The_list_shows_the_active_sites_of_each_employee_and_not_the_ended_ones()
    {
        using var admin = await AdminAsync();
        var siteA = await admin.NewSiteAsync();
        var siteB = await admin.NewSiteAsync();
        var siteC = await admin.NewSiteAsync();
        var multi = await factory.NewEmployeeAsync(admin);
        var none = await factory.NewEmployeeAsync(admin);
        await AssignOkAsync(admin, multi.Id, siteA.Id);
        await AssignOkAsync(admin, multi.Id, siteB.Id);
        var gone = await AssignOkAsync(admin, multi.Id, siteC.Id);
        (await EndAsync(admin, multi.Id, gone.Id)).Dispose();

        var rows = await EmployeesAsync(admin, string.Empty);

        var sites = rows.Single(row => row.Id == multi.Id).ActiveSites;
        Assert.Equal(
            new[] { (siteA.Id, siteA.Name), (siteB.Id, siteB.Name) }.OrderBy(pair => pair.Name, StringComparer.Ordinal),
            sites.Select(site => (site.SiteId, site.SiteName)).OrderBy(pair => pair.SiteName, StringComparer.Ordinal));
        Assert.Empty(rows.Single(row => row.Id == none.Id).ActiveSites);
    }

    [Fact]
    public async Task The_detail_lists_assignments_active_first_then_ended_each_newest_start_first()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var oldEnded = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id, "2025-01-01");
        var newEnded = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id, "2025-02-01");
        var oldActive = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id, "2025-03-01");
        var newActive = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id, "2025-04-01");
        (await EndAsync(admin, employee.Id, oldEnded.Id, "2025-05-01")).Dispose();
        (await EndAsync(admin, employee.Id, newEnded.Id, "2025-05-01")).Dispose();

        var detail = await GetDetailAsync(admin, employee.Id);

        Assert.Equal([newActive.Id, oldActive.Id, newEnded.Id, oldEnded.Id], detail.Assignments.Select(row => row.Id));
        Assert.Equal(newActive, detail.Assignments[0]);
    }

    [Fact]
    public async Task Assigning_to_two_sites_then_ending_one_is_reflected_on_both_sides()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var siteA = await admin.NewSiteAsync();
        var siteB = await admin.NewSiteAsync();
        var rowA = await AssignOkAsync(admin, employee.Id, siteA.Id);
        var rowB = await AssignOkAsync(admin, employee.Id, siteB.Id);

        Assert.Equal(employee.Id, Assert.Single(await ListAsync(admin, siteA.Id)).EmployeeId);
        Assert.Equal(employee.Id, Assert.Single(await ListAsync(admin, siteB.Id)).EmployeeId);
        Assert.Contains(await EmployeesAsync(admin, $"?siteId={siteA.Id}"), row => row.Id == employee.Id);
        Assert.Contains(await EmployeesAsync(admin, $"?siteId={siteB.Id}"), row => row.Id == employee.Id);

        (await EndAsync(admin, employee.Id, rowA.Id, "2025-04-01")).Dispose();

        var ended = Assert.Single(await ListAsync(admin, siteA.Id));
        Assert.False(ended.IsActive);
        Assert.Equal(new DateOnly(2025, 4, 1), ended.EndDate);
        var stillActive = Assert.Single(await ListAsync(admin, siteB.Id));
        Assert.True(stillActive.IsActive);
        Assert.Null(stillActive.EndDate);
        Assert.Empty(await EmployeesAsync(admin, $"?siteId={siteA.Id}"));
        Assert.Contains(await EmployeesAsync(admin, $"?siteId={siteB.Id}"), row => row.Id == employee.Id);

        var detail = await GetDetailAsync(admin, employee.Id);
        Assert.Equal(2, detail.Assignments.Count);
        Assert.True(detail.Assignments[0].IsActive);
        Assert.Equal(rowB.Id, detail.Assignments[0].Id);
        Assert.False(detail.Assignments[1].IsActive);
        Assert.Equal(rowA.Id, detail.Assignments[1].Id);
        Assert.Equal(siteA.Name, detail.Assignments[1].SiteName);
    }
}
