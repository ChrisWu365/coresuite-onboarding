using System.Net;
using CoreSuite.Modules.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Assign and publish lock the document first and the employees (shared, in id order) second.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsAssignConcurrencyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task AssertWaitsAsync(string lockSql, Func<Task<HttpResponseMessage>> send, string because)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync(lockSql);

        var request = send();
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
    [Trait("AC", "AC-05.6")]
    public async Task Assigning_waits_for_the_row_lock_of_the_document()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        // NO KEY UPDATE conflicts with the handler's FOR UPDATE but not with the key-share lock the insert's foreign key takes.
        await AssertWaitsAsync(
            $"SELECT id FROM hr.hs_documents WHERE id = '{document.Id}' FOR NO KEY UPDATE",
            () => AssignHsAsync(admin, document.Id, new { employeeIds = new[] { employee.Id } }),
            "The assignment finished while another transaction held the document's row lock.");
        Assert.Single(await factory.AcksOfDocumentAsync(document.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.6")]
    public async Task Assigning_waits_for_a_change_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        // NO KEY UPDATE conflicts with FOR SHARE but not with the foreign key's key share, so only the handler's lock waits.
        await AssertWaitsAsync(
            $"SELECT id FROM hr.employees WHERE id = '{employee.Id}' FOR NO KEY UPDATE",
            () => AssignHsAsync(admin, document.Id, new { employeeIds = new[] { employee.Id } }),
            "The assignment finished while another transaction was changing the employee.");
        Assert.Single(await factory.AcksOfDocumentAsync(document.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.9")]
    public async Task Publishing_waits_for_a_change_of_an_employee_it_retargets()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);

        await AssertWaitsAsync(
            $"SELECT id FROM hr.employees WHERE id = '{employee.Id}' FOR NO KEY UPDATE",
            () => PublishAsync(admin, document.Id, Pdf()),
            "The publish finished while another transaction was changing an assignee.");
        Assert.Equal(2, (await factory.AcksOfDocumentAsync(document.Id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-05.9")]
    public async Task An_assign_racing_a_publish_never_misses_the_new_version()
    {
        using var admin = await AdminAsync();
        var early = await factory.NewEmployeeAsync(admin);
        var racing = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, early.Id);

        var responses = await Task.WhenAll(
            AssignHsAsync(admin, document.Id, new { employeeIds = new[] { racing.Id } }), PublishAsync(admin, document.Id, Pdf()));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        foreach (var employee in new[] { early, racing })
        {
            var versions = (await factory.AcksOfAsync(document.Id, employee.Id)).Select(row => row.DocumentVersion).ToList();
            Assert.Contains(2, versions);
            Assert.Equal(versions.Distinct().Count(), versions.Count);
        }

        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    [Trait("AC", "AC-05.9")]
    public async Task A_new_version_row_written_behind_the_publishs_back_is_answered_with_409_and_leaves_nothing_behind()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        var files = factory.StoredFiles();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // With foreign-key triggers off, the uncommitted raw v2 row takes no lock on the document or the employee, so the
        // publish gets past its locks and its retarget pre-check and meets the unique index.
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.hs_acknowledgements (id, employee_id, hs_document_id, document_version, status, assigned_at)
            VALUES ({Guid.NewGuid()}, {employee.Id}, {document.Id}, 2, 'Pending', now())
            """);

        var request = PublishAsync(admin, document.Id, Pdf());
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The publish finished although an uncommitted row held the unique index entry.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Another version was published at the same time. Reload and try again.", await ErrorAsync(response, "status"));
        Assert.Equal(1, (await factory.HsRowAsync(document.Id)).CurrentVersion);
        Assert.Single(await factory.HsVersionsAsync(document.Id));
        Assert.Equal(files, factory.StoredFiles());
        Assert.Single(await factory.HsAssignedAuditAsync(employee.Id));
    }
}
