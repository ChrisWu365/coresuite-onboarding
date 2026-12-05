using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the employee activation tests.</summary>
internal static class EmployeeActivationKit
{
    public static Task<HttpResponseMessage> ActivateAsync(HttpClient client, Guid id, object? body = null) =>
        client.PostAsJsonAsync($"{EmployeesUrl}/{id}/activate", body ?? new { });

    public static async Task<EmployeeDetail> ActivateOkAsync(HttpClient admin, Guid id, object? body = null)
    {
        using var response = await ActivateAsync(admin, id, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeDetail>())!;
    }

    /// <summary>An onboarding employee with one <c>Signed</c> contract: nothing but H&amp;S can still block activation.</summary>
    public static async Task<EmployeeResponse> NewSignedEmployeeAsync(this ApiFactory factory, HttpClient admin)
    {
        var employee = await factory.NewEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToAsync(ContractStatus.Signed, contract.Id);
        return employee;
    }

    public static async Task<EmployeeResponse> NewActiveEmployeeAsync(this ApiFactory factory, HttpClient admin)
    {
        var employee = await factory.NewSignedEmployeeAsync(admin);
        await ActivateOkAsync(admin, employee.Id);
        return employee;
    }

    public static async Task<string[]> MissingItemsAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return [.. problem.RootElement.GetProperty("missingItems").EnumerateArray().Select(item => item.GetString()!)];
    }

    public static async Task<List<AuditLog>> ActivationAuditAsync(this ApiFactory factory, Guid employeeId) =>
        [.. (await factory.EmployeeAuditAsync(employeeId)).Where(log => log.Action == EmployeeAuditActions.Activated)];
}
