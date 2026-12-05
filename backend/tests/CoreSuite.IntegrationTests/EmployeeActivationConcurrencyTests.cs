using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeActivationKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Activation locks the employee row, so it serializes with H&amp;S assignments (which share-lock it).</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeActivationConcurrencyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.1")]
    public async Task Activating_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // KEY SHARE conflicts with the handler's FOR UPDATE but not with its own status UPDATE, so only the lock waits.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR KEY SHARE");

        var request = ActivateAsync(admin, employee.Id);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The activation finished while another transaction held the employee's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-06.2")]
    public async Task An_h_and_s_assignment_in_flight_is_seen_by_the_readiness_check()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // What an H&S assignment does: share-lock the employee, then insert the Pending row (not yet committed).
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR SHARE");
        db.HsAcknowledgements.Add(HsAcknowledgement.Create(employee.Id, document.Id, 1, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();

        var request = ActivateAsync(admin, employee.Id);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The activation finished while an assignment was still in flight.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(["H&S: 1 pending"], await MissingItemsAsync(response));
        Assert.Equal(LifecycleStatus.OnboardingInProgress, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
    }
}
