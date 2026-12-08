using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Sites;
using static CoreSuite.IntegrationTests.DashboardKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

[Collection(SharedApiDefinition.Name)]
public class DashboardSiteHeadcountTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.15")]
    public async Task A_site_counts_the_active_assignments_of_active_employees_and_an_empty_site_shows_zero()
    {
        using var admin = await AdminAsync();
        var busy = await admin.NewSiteAsync();
        var empty = await admin.NewSiteAsync();
        foreach (var _ in Enumerable.Range(0, 2))
        {
            var employee = await factory.NewActiveEmployeeAsync(admin);
            await AssignOkAsync(admin, employee.Id, busy.Id);
        }

        var headcount = await HeadcountAsync(admin);

        Assert.Equal(2, headcount.Single(row => row.SiteId == busy.Id).Headcount);
        var zero = headcount.Single(row => row.SiteId == empty.Id);
        Assert.Equal(0, zero.Headcount);
        Assert.Equal(empty.Name, zero.SiteName);
    }

    [Fact]
    [Trait("AC", "AC-06.15")]
    public async Task Employees_who_are_not_active_and_ended_assignments_are_not_counted()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        var active = await factory.NewActiveEmployeeAsync(admin);
        var onboarding = await factory.NewLegacyEmployeeAsync(admin);
        var offboarding = await factory.NewOffboardingEmployeeAsync(admin);
        var leaver = await factory.NewActiveEmployeeAsync(admin);
        await AssignOkAsync(admin, active.Id, site.Id);
        await AssignOkAsync(admin, onboarding.Id, site.Id);
        await AssignOkAsync(admin, offboarding.Id, site.Id);
        var ended = await AssignOkAsync(admin, leaver.Id, site.Id);
        using (await EndAsync(admin, leaver.Id, ended.Id))
        {
        }

        var headcount = await HeadcountAsync(admin);

        Assert.Equal(1, headcount.Single(row => row.SiteId == site.Id).Headcount);
    }

    [Fact]
    [Trait("AC", "AC-06.15")]
    public async Task Inactive_sites_are_left_out_and_the_rest_are_ordered_by_name()
    {
        using var admin = await AdminAsync();
        var hidden = await admin.NewSiteAsync(active: false);
        var suffix = Guid.NewGuid().ToString("N");
        var last = await CreateSiteAsync(admin, $"Zzz-{suffix}");
        var first = await CreateSiteAsync(admin, $"Aaa-{suffix}");

        var headcount = await HeadcountAsync(admin);

        Assert.DoesNotContain(headcount, row => row.SiteId == hidden.Id);
        var ids = headcount.Select(row => row.SiteId).ToList();
        Assert.True(ids.IndexOf(first) >= 0 && ids.IndexOf(first) < ids.IndexOf(last));
    }

    private static async Task<Guid> CreateSiteAsync(HttpClient admin, string name)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/sites", new { name, address = "" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SiteResponse>())!.Id;
    }
}
