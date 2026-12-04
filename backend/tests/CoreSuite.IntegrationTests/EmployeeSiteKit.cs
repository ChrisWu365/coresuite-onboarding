using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.Sites;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the site assignment tests.</summary>
internal static class EmployeeSiteKit
{
    public static string SitesUrl(Guid employeeId) => $"{EmployeesUrl}/{employeeId}/sites";

    public static string EndUrl(Guid employeeId, Guid assignmentId) => $"{SitesUrl(employeeId)}/{assignmentId}/end";

    public static object AssignBody(Guid siteId, string startDate = "2025-03-01", string? role = "Cook") =>
        new { siteId, roleAtSite = role, startDate };

    public static Task<HttpResponseMessage> AssignAsync(HttpClient client, Guid employeeId, object body) =>
        client.PostAsJsonAsync(SitesUrl(employeeId), body);

    public static Task<HttpResponseMessage> EndAsync(HttpClient client, Guid employeeId, Guid assignmentId, string endDate = "2025-04-01") =>
        client.PostAsJsonAsync(EndUrl(employeeId, assignmentId), new { endDate });

    public static async Task<SiteResponse> NewSiteAsync(this ApiFactory factory, HttpClient admin, bool active = true)
    {
        using var created = await admin.PostAsJsonAsync("/api/admin/sites", new { name = SitesApiTests.UniqueName("Assign"), address = "" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var site = (await created.Content.ReadFromJsonAsync<SiteResponse>())!;
        if (!active)
        {
            using var response = await admin.PutAsJsonAsync($"/api/admin/sites/{site.Id}/active", new { isActive = false });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        return site;
    }

    public static async Task<EmployeeSiteResponse> AssignOkAsync(HttpClient admin, Guid employeeId, Guid siteId, string startDate = "2025-03-01")
    {
        using var response = await AssignAsync(admin, employeeId, AssignBody(siteId, startDate));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeSiteResponse>())!;
    }

    public static Task<List<EmployeeSite>> AssignmentsOfAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.EmployeeSites.AsNoTracking().Where(row => row.EmployeeId == employeeId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync());

    /// <summary>Today as the business sees it (the Pacific/Auckland calendar day), which the API compares dates with.</summary>
    public static DateOnly NzToday() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland")).DateTime);

    public static Task<HttpResponseMessage> SetActiveAsync(HttpClient admin, Guid siteId, bool isActive, bool? endActiveAssignments = null) =>
        admin.PutAsJsonAsync($"/api/admin/sites/{siteId}/active", endActiveAssignments is { } end
            ? new { isActive, endActiveAssignments = end }
            : (object)new { isActive });

    public static async Task<string?> ErrorAsync(HttpResponseMessage response, string key)
    {
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        return problem.GetProperty("errors").GetProperty(key)[0].GetString();
    }
}
