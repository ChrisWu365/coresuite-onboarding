using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 47, AC-47.26: a site is not deactivated when the number of assignments is no longer the one shown.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteExpectedCountTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static Task<HttpResponseMessage> DeactivateAsync(HttpClient admin, Guid siteId, int expected) =>
        admin.PutAsJsonAsync($"/api/admin/sites/{siteId}/active", new { isActive = false, endActiveAssignments = true, expectedAssignmentCount = expected });

    private Task<bool> IsActiveAsync(Guid siteId) =>
        factory.QueryAsync(db => db.Sites.AsNoTracking().Where(site => site.Id == siteId).Select(site => site.IsActive).SingleAsync());

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 2)]
    [InlineData(2, 0)]
    [Trait("AC", "AC-47.26")]
    public async Task A_different_number_answers_409_with_the_real_one_and_changes_nothing(int expected, int actual)
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        var employees = new List<Guid>();
        for (var i = 0; i < actual; i++)
        {
            var employee = await factory.NewEmployeeAsync(admin);
            await AssignOkAsync(admin, employee.Id, site.Id);
            employees.Add(employee.Id);
        }

        using var response = await DeactivateAsync(admin, site.Id, expected);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(actual, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("activeAssignmentCount").GetInt32());
        Assert.True(await IsActiveAsync(site.Id));
        foreach (var id in employees)
        {
            Assert.True(Assert.Single(await factory.AssignmentsOfAsync(id)).IsActive);
            Assert.Single(await factory.EmployeeAuditAsync(id));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [Trait("AC", "AC-47.26")]
    public async Task The_shown_number_deactivates_the_site(int actual)
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        if (actual == 1)
        {
            await AssignOkAsync(admin, (await factory.NewEmployeeAsync(admin)).Id, site.Id);
        }

        using var response = await DeactivateAsync(admin, site.Id, actual);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(await IsActiveAsync(site.Id));
    }

    [Fact]
    [Trait("AC", "AC-47.26")]
    public async Task A_negative_number_is_400()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();

        using var response = await DeactivateAsync(admin, site.Id, -1);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await IsActiveAsync(site.Id));
    }
}
