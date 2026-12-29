using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the right-to-work tests (slice 56).</summary>
internal static class RightToWorkKit
{
    public static string Url(Guid id) => $"{EmployeeTestKit.EmployeesUrl}/{id}/right-to-work";

    public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static object Body(string? status, DateOnly? expiry, uint version) =>
        new { workRightsStatus = status, visaExpiryDate = expiry is { } date ? Iso(date) : null, version };

    /// <summary>A person who already works here: no candidate and no recorded right to work.</summary>
    public static Task<Employee> NewImportedAsync(this ApiFactory factory) => factory.QueryAsync(async db =>
    {
        var employee = Employee.Import(
            "Imported Person", $"imported-{Guid.NewGuid():N}@example.com", "Cook",
            new EmployeeProfile(null, null, null, null, null, null, new DateOnly(2024, 1, 1)), EmployeeSiteKit.NzToday());
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return employee;
    });

    public static async Task<HttpResponseMessage> PutRightToWorkAsync(
        this HttpClient client, Guid id, string? status, DateOnly? expiry, uint? version = null) =>
        await client.PutAsJsonAsync(Url(id), Body(status, expiry, version ?? (await EmployeeTestKit.GetDetailAsync(client, id)).Version));

    public static async Task<EmployeeDetail> RecordAsync(this HttpClient client, Guid id, string status, DateOnly? expiry)
    {
        using var response = await client.PutRightToWorkAsync(id, status, expiry);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeDetail>())!;
    }

    /// <summary>The keys of the <c>errors</c> object of a refusal.</summary>
    public static async Task<string[]> ErrorKeysAsync(this HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return [.. body.RootElement.GetProperty("errors").EnumerateObject().Select(property => property.Name)];
    }
}
