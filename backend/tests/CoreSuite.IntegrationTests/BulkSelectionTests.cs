using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployeeIds;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce), Trait("AC", "AC-53.5")]
public class BulkSelectionTests(ApiFactory factory)
{
    private static readonly string[] Orders = ["Newest", "Name", "StartDate"];

    [Fact]
    public async Task The_ids_are_the_lists_people_for_every_filter_and_order()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var ids = await factory.PeopleAsync(
            new Person("Mia", StartDate: new(2025, 1, 1)), new Person("ann", LifecycleStatus.OnboardingInProgress),
            new Person("Zed", LifecycleStatus.Inactive), new Person("Bo", LifecycleStatus.OffboardingInProgress, LastDay: NzToday().AddDays(-2)),
            new Person("Cal", StartDate: new(2026, 1, 1), VisaExpiry: NzToday().AddDays(-3)));
        var site = await company.Admin.NewSiteAsync();
        await AssignOkAsync(company.Admin, ids[0], site.Id);
        string[] filters =
        [
            "", "lifecycleStatus=Active", "currentOnly=true", $"siteId={site.Id}", "withoutSite=true", "task=LastDayPassed",
            "task=VisaExpired", "search=a",
        ];
        foreach (var query in filters.SelectMany(filter => Orders.Select(sort => $"sort={sort}&{filter}")))
        {
            var page = (await company.Admin.GetFromJsonAsync<EmployeePage>($"/api/admin/employees?{query}"))!;

            var selection = (await company.Admin.GetFromJsonAsync<EmployeeSelection>($"{IdsUrl}?{query}"))!;

            Assert.Equal(page.Items.Select(item => item.Id), selection.Ids);
            Assert.Equal(page.TotalCount, selection.TotalCount);
        }
    }

    [Fact]
    public async Task More_than_500_matches_give_the_first_500_and_the_total()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        await factory.PeopleAsync([.. Enumerable.Range(0, 501).Select(index => new Person($"Person {index:D3}"))]);

        var selection = (await company.Admin.GetFromJsonAsync<EmployeeSelection>($"{IdsUrl}?sort=Name"))!;

        Assert.Equal((500, 501), (selection.Ids.Length, selection.TotalCount));
    }

    [Theory]
    [InlineData("search=", 255)]
    public async Task A_search_over_254_characters_is_400(string query, int length)
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();

        using var response = await company.Admin.GetAsync($"{IdsUrl}?{query}{new string('a', length)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
