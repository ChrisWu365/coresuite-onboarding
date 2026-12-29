using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A company of its own with a signed-in admin, so a test sees only its own people.</summary>
internal sealed record BulkCompany(string Tenant, HttpClient Admin) : IDisposable
{
    /// <summary>Makes the test's own database helpers work in this company; called by the test, as an ambient value does not flow back from a helper.</summary>
    public IDisposable Enter() => TenantScopeKit.Working(Tenant);

    public void Dispose() => Admin.Dispose();
}

/// <summary>Shared steps of the bulk action tests.</summary>
internal static class BulkKit
{
    public const string IdsUrl = "/api/admin/employees/ids";
    public const string SiteUrl = "/api/admin/employees/bulk/site";
    public const string DocumentsUrl = "/api/admin/employees/bulk/hs-documents";
    public const string LinksUrl = "/api/admin/employees/bulk/hs-links/email";

    public static async Task<BulkCompany> CompanyAsync(this ApiFactory factory)
    {
        var tenant = await factory.CreateTenantAsync($"Bulk {Guid.NewGuid():N}");
        var admin = await factory.SignInAsync(await factory.CreateAdminAsync(tenant), tenant);
        return new BulkCompany(tenant, admin);
    }

    /// <summary>People of the tenant the test is working in, as ids in the given order.</summary>
    public static Task<Guid[]> PeopleAsync(this ApiFactory factory, params Person[] people) => factory.QueryAsync(async db =>
        (await PagedListSeed.AddPeopleAsync(db, people)).Select(employee => employee.Id).ToArray());

    public static object SiteBody(Guid[] employeeIds, Guid siteId, bool validateOnly, DateOnly? startDate = null) =>
        new { employeeIds, siteId, roleAtSite = "Cook", startDate = startDate ?? NzToday(), validateOnly };

    public static object DocumentsBody(Guid[] employeeIds, Guid[] hsDocumentIds, bool validateOnly) =>
        new { employeeIds, hsDocumentIds, validateOnly };

    public static object LinksBody(Guid[] employeeIds, bool validateOnly) => new { employeeIds, validateOnly };

    public static async Task<BulkResult> BulkOkAsync(this HttpClient client, string url, object body)
    {
        using var response = await client.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BulkResult>())!;
    }

    public static (Guid, BulkOutcome)[] Outcomes(this BulkResult result) =>
        [.. result.People.Select(person => (person.EmployeeId, person.Outcome))];
}
