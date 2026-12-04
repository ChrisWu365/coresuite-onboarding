using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.EmployeeUploadKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An employee upload runs in turn with other changes to the same employee.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeUploadLockTests(ApiFactory factory)
{
    [Fact]
    public async Task Upload_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // NO KEY UPDATE conflicts with the handler's FOR UPDATE but not with the key-share lock the foreign key of an
        // inserted document takes, so only the handler's own lock can make the upload wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR NO KEY UPDATE");

        var request = PostEmployeeUploadAsync(admin, employee.Id, Pdf(), DocumentTypeIds.Other);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The upload finished while another transaction held the employee's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, (await factory.EmployeeAuditAsync(employee.Id)).Count(log => log.Action == EmployeeAuditActions.DocumentUploaded));
    }
}
