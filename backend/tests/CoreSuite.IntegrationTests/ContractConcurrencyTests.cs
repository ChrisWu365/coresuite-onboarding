using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Contracts.CreateContract;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Contract changes run in turn with the changes they depend on.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractConcurrencyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-04.14")]
    public async Task Two_simultaneous_cancels_give_one_200_one_409_and_one_audit_row()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);

        var responses = await Task.WhenAll(CancelAsync(admin, contract.Id), CancelAsync(admin, contract.Id));

        try
        {
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
            Assert.Single(await factory.ContractAuditAsync(contract.Id), log => log.Action == ContractAuditActions.Cancelled);
            Assert.Equal(ContractStatus.Cancelled, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Cancelling_waits_for_the_row_lock_of_the_contract()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // KEY SHARE conflicts only with FOR UPDATE: the cancelling UPDATE (no key change) would pass it, so only the
        // handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contracts WHERE id = {contract.Id} FOR KEY SHARE");

        var request = CancelAsync(admin, contract.Id);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The cancel finished while another transaction held the contract's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-04.10")]
    public async Task Uploading_the_signed_pdf_waits_for_the_row_lock_of_the_contract()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToAsync(ContractStatus.Sent, contract.Id);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // KEY SHARE conflicts only with FOR UPDATE: the signing UPDATE (no key change) would pass it, so only the
        // handler's own lock can make the request wait. That lock is held across the file write, so a concurrent cancel
        // can never leave a signed PDF on a cancelled contract.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contracts WHERE id = {contract.Id} FOR KEY SHARE");

        var request = SignAsync(admin, contract.Id, Pdf());
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The signed upload finished while another transaction held the contract's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Creating_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // NO KEY UPDATE conflicts with the handler's FOR UPDATE but not with the key-share lock the foreign key of an
        // inserted contract takes, so only the handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR NO KEY UPDATE");

        var request = PostContractAsync(admin, employee.Id, Pdf());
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
    }

    [Fact]
    public async Task A_failing_save_removes_the_stored_file_and_leaves_no_contract_document_or_audit_row()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var filesBefore = factory.StoredFiles();
        await using var scope = factory.Services.CreateAsyncScope();
        // An actor wider than audit_logs.actor (100 characters): the database refuses the audit row after the file was stored.
        var handler = ActivatorUtilities.CreateInstance<CreateContractHandler>(scope.ServiceProvider, new FakeUser(new string('a', 101)));
        var pdf = Pdf();
        using var content = new MemoryStream(pdf);
        var file = new FormFile(content, 0, pdf.Length, "file", "agreement.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };
        var request = new CreateContractRequest { Title = "Agreement", File = file };

        await Assert.ThrowsAsync<DbUpdateException>(() => handler.HandleAsync(employee.Id, request, CancellationToken.None));

        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Empty(await factory.ContractsOfAsync(employee.Id));
        Assert.Empty(await factory.EmployeeDocumentsAsync(employee.Id));
    }

    private sealed class FakeUser(string userId) : ICurrentUser
    {
        public string? UserId => userId;

        public string? Email => null;
    }
}
