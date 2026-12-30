using System.Net;
using System.Text.Json;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.PagedListKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Until when an assignment shows a person (slice 55), by the New Zealand day.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteLimitDateTests(ApiFactory factory)
{
    [Theory]
    [Trait("AC", "AC-55.12")]
    [InlineData(-1, HttpStatusCode.NotFound)]
    [InlineData(0, HttpStatusCode.OK)]
    [InlineData(1, HttpStatusCode.OK)]
    public async Task An_active_assignment_shows_the_person_until_the_end_of_its_last_day(int endsInDays, HttpStatusCode expected)
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        var start = NzToday().AddDays(-30).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var end = NzToday().AddDays(endsInDays).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await factory.OwnerExecuteAsync(
            $"UPDATE hr.employee_sites SET is_active = true, start_date = '{start}', end_date = '{end}' WHERE employee_id = '{company.Ended.Id}'");

        using var response = await company.Client.GetAsync($"{Employees}/{company.Ended.Id}");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-55.12")]
    public async Task A_person_who_left_is_not_seen()
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        var today = NzToday().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await StartOffboardingOkAsync(company.Owner, company.Own.Id, new { offboardingDate = today });
        await CompleteOffboardingOkAsync(company.Owner, company.Own.Id);

        using var response = await company.Client.GetAsync($"{Employees}/{company.Own.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-55.28")]
    public async Task The_people_of_a_site_are_read_with_their_assignments_in_one_statement()
    {
        var company = await factory.NewSiteCompanyAsync();
        var before = factory.Statements.Count;

        using var response = await company.Owner.GetAsync($"/api/admin/sites/{company.SiteA}/assignments");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(4, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetArrayLength());
        // Does the site exist, then assignments joined to people.
        Assert.Equal(2, factory.Statements.Count - before);
    }
}
