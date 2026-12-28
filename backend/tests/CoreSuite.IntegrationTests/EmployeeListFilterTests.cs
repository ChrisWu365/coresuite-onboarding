using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 52: the tab counts and the filters of the employee list agree with each other.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeListFilterTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-52.7")]
    [Trait("AC", "AC-52.9")]
    public async Task Every_count_is_the_total_of_its_tab_under_the_same_search_and_named_filter()
    {
        var today = EmployeeSiteKit.NzToday();
        var (tenant, client) = await factory.NewListTenantAsync();
        var siteId = await factory.InTenantAsync(tenant, async db =>
        {
            var people = await PagedListSeed.AddPeopleAsync(db,
            [
                new("Kea Onboarding", LifecycleStatus.OnboardingInProgress),
                new("Kea Active"), new("Tui Active"), new("Kea Sited"), new("Tui Sited"),
                new("Kea Passed", LifecycleStatus.OffboardingInProgress, LastDay: today.AddDays(-2)),
                new("Tui Leaving", LifecycleStatus.OffboardingInProgress),
                new("Kea Gone", LifecycleStatus.Inactive), new("Tui Gone", LifecycleStatus.Inactive),
            ]);
            var site = DashboardSeed.AddSite(db, "Yard");
            await db.SaveChangesAsync();
            foreach (var person in people.Where(row => row.FullName.EndsWith("Sited", StringComparison.Ordinal) || row.FullName == "Kea Passed"))
            {
                DashboardSeed.Assign(db, person, site);
            }

            await db.SaveChangesAsync();
            return site.Id;
        });

        // The whole list: the counts and both exact filters by name.
        var all = await client.EmployeePageAsync();
        Assert.Equal(new EmployeeCounts(7, 1, 4, 2, 2), all.Counts);
        Assert.Equal(9, all.TotalCount);
        Assert.Equal(["Kea Passed", "Kea Sited", "Tui Sited"], (await client.AllEmployeesAsync($"?siteId={siteId}")).Select(row => row.FullName).Order(StringComparer.Ordinal));
        Assert.Equal(6, (await client.AllEmployeesAsync("?withoutSite=true")).Count);
        Assert.Equal(["Kea Passed"], (await client.AllEmployeesAsync("?task=LastDayPassed")).Select(row => row.FullName));

        var statuses = Enum.GetValues<LifecycleStatus>();
        foreach (var filter in new[] { "", "&search=kea", $"&siteId={siteId}", "&withoutSite=true", "&task=LastDayPassed", $"&search=tui&siteId={siteId}&sort=Name" })
        {
            var rows = await client.AllEmployeesAsync($"?sort=Newest{filter}");
            var expected = new EmployeeCounts(
                rows.Count(row => row.LifecycleStatus != LifecycleStatus.Inactive),
                rows.Count(row => row.LifecycleStatus == LifecycleStatus.OnboardingInProgress),
                rows.Count(row => row.LifecycleStatus == LifecycleStatus.Active),
                rows.Count(row => row.LifecycleStatus == LifecycleStatus.OffboardingInProgress),
                rows.Count(row => row.LifecycleStatus == LifecycleStatus.Inactive));

            var current = await client.EmployeePageAsync($"?currentOnly=true{filter}");
            Assert.Equal((expected, expected.Current), (current.Counts, current.TotalCount));
            Assert.Equal(expected, (await client.EmployeePageAsync($"?page=4{filter}")).Counts);
            foreach (var status in statuses)
            {
                var tab = await client.EmployeePageAsync($"?lifecycleStatus={status}{filter}");
                var count = rows.Count(row => row.LifecycleStatus == status);
                Assert.Equal((expected, count, count), (tab.Counts, tab.TotalCount, tab.Items.Count));
                Assert.All(tab.Items, row => Assert.Equal(status, row.LifecycleStatus));
                var both = await client.EmployeePageAsync($"?currentOnly=true&lifecycleStatus={status}{filter}");
                Assert.Equal(status == LifecycleStatus.Inactive ? 0 : count, both.TotalCount);
            }
        }
    }

    [Fact]
    [Trait("AC", "AC-52.9")]
    public async Task A_task_without_its_permission_is_403_whatever_else_is_asked()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

        using var response = await admin.GetWithoutAsync(
            $"{PagedListKit.Employees}?task=VisaExpired&search=a&page=0", Access.NoPersonal.Without);

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }
}
