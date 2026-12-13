using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.HsPortalKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Acknowledging through the link locks the employee (shared) and then the acknowledgement row.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsPortalConcurrencyTests(ApiFactory factory)
{
    private async Task<(Guid DocumentId, Guid EmployeeId, Guid AckId, string Token)> SetUpAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        // The employee first: a document that existed at the activation is acknowledged or pending from the start.
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        return (document.Id, employee.Id, await factory.AckIdAsync(document.Id, employee.Id, 1), await LinkTokenAsync(admin, employee.Id));
    }

    private async Task AssertAcknowledgeWaitsAsync(string lockSql, Guid ackId, string token, string because)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync(lockSql);
        using var client = factory.CreateClient();

        var request = client.PostAsync(ItemUrl(token, ackId), null);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, because);
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.13")]
    public async Task Acknowledging_waits_for_the_row_lock_of_the_acknowledgement()
    {
        var (documentId, employeeId, ackId, token) = await SetUpAsync();

        // KEY SHARE conflicts only with the handler's FOR UPDATE, not with its own UPDATE of the status column.
        await AssertAcknowledgeWaitsAsync(
            $"SELECT id FROM hr.hs_acknowledgements WHERE id = '{ackId}' FOR KEY SHARE",
            ackId, token, "The acknowledgement finished while another transaction held the row's lock.");

        Assert.Equal(HsAcknowledgementStatus.Acknowledged, (await factory.AcksOfAsync(documentId, employeeId)).Single().Status);
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    public async Task Acknowledging_waits_for_a_change_of_the_employee()
    {
        var (_, _, ackId, token) = await SetUpAsync();
        var employeeId = (await factory.QueryAsync(db => db.HsAcknowledgements.AsNoTracking().SingleAsync(row => row.Id == ackId))).EmployeeId;

        // NO KEY UPDATE conflicts with the handler's FOR SHARE, so an offboarding cannot slip in between check and write.
        await AssertAcknowledgeWaitsAsync(
            $"SELECT id FROM hr.employees WHERE id = '{employeeId}' FOR NO KEY UPDATE",
            ackId, token, "The acknowledgement finished while another transaction was changing the employee.");
    }

    [Fact]
    [Trait("AC", "AC-05.13")]
    public async Task Two_simultaneous_acknowledgements_leave_one_timestamp_and_one_audit_row()
    {
        var (documentId, employeeId, ackId, token) = await SetUpAsync();
        using var client = factory.CreateClient();

        var responses = await Task.WhenAll(client.PostAsync(ItemUrl(token, ackId), null), client.PostAsync(ItemUrl(token, ackId), null));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(HsAcknowledgementStatus.Acknowledged, (await factory.AcksOfAsync(documentId, employeeId)).Single().Status);
        Assert.Single(await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == employeeId && log.Action == "HsAcknowledged"
            && log.Actor == AuditLog.EmployeeLinkActor).ToListAsync()));
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }
}
