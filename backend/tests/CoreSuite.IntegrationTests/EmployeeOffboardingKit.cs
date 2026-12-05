using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the offboarding tests.</summary>
internal static class EmployeeOffboardingKit
{
    public const string OffboardingDate = "2026-03-31";

    public static string OffboardingUrl(Guid id) => $"{EmployeesUrl}/{id}/offboarding";

    public static string CompleteUrl(Guid id) => $"{OffboardingUrl(id)}/complete";

    public static Task<HttpResponseMessage> StartOffboardingAsync(HttpClient client, Guid id, object? body = null) =>
        client.PostAsJsonAsync(OffboardingUrl(id), body ?? new { offboardingDate = OffboardingDate });

    public static Task<HttpResponseMessage> CompleteOffboardingAsync(HttpClient client, Guid id) =>
        client.PostAsync(CompleteUrl(id), null);

    public static async Task<EmployeeDetail> StartOffboardingOkAsync(HttpClient admin, Guid id, object? body = null)
    {
        using var response = await StartOffboardingAsync(admin, id, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeDetail>())!;
    }

    public static async Task<EmployeeDetail> CompleteOffboardingOkAsync(HttpClient admin, Guid id)
    {
        using var response = await CompleteOffboardingAsync(admin, id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeDetail>())!;
    }

    /// <summary>An <c>Active</c> employee whose offboarding has started.</summary>
    public static async Task<EmployeeResponse> NewOffboardingEmployeeAsync(this ApiFactory factory, HttpClient admin)
    {
        var employee = await factory.NewActiveEmployeeAsync(admin);
        await StartOffboardingOkAsync(admin, employee.Id);
        return employee;
    }

    /// <summary>An employee whose offboarding is complete: <c>Inactive</c>, the only status no lifecycle trigger leaves.</summary>
    public static async Task<EmployeeResponse> NewInactiveEmployeeAsync(this ApiFactory factory, HttpClient admin)
    {
        var employee = await factory.NewOffboardingEmployeeAsync(admin);
        await CompleteOffboardingOkAsync(admin, employee.Id);
        return employee;
    }

    /// <summary>The stored value of the encrypted notes column (ciphertext), or null.</summary>
    public static Task<string?> RawOffboardingNotesAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.Database.SqlQuery<string?>($"SELECT offboarding_notes AS \"Value\" FROM hr.employees WHERE id = {id}").SingleAsync());

    public static async Task<List<AuditLog>> AuditOfAsync(this ApiFactory factory, Guid employeeId, string action) =>
        [.. (await factory.EmployeeAuditAsync(employeeId)).Where(log => log.Action == action)];

    /// <summary>
    /// Runs <paramref name="hold"/> in a transaction that stays open, sends the request, and proves it waits for that
    /// transaction (so the handler's lock is what holds it); then commits and returns the response.
    /// </summary>
    public static async Task<HttpResponseMessage> SendWhileHeldAsync(
        this ApiFactory factory, Func<HrDbContext, Task> hold, Func<Task<HttpResponseMessage>> send)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await hold(db);

        var request = send();
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The request finished while another transaction held the lock it needs.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        return await request.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
