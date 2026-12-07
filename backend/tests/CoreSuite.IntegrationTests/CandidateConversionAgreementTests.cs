using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Converting a candidate whose agreement is out: the agreement moves to the employee and the candidate is done.</summary>
[Collection(SharedApiDefinition.Name)]
[Trait("AC", "AC-13.23")]
public class CandidateConversionAgreementTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Converting_a_contract_ready_candidate_moves_the_agreement_to_the_employee_as_sent_and_it_can_be_signed()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var agreement = Assert.Single(await factory.ContractsOfCandidateAsync(id));

        var employee = await ConvertAsync(admin, id);

        var candidate = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.Active, candidate.Status);
        Assert.Equal(employee.Id, candidate.ConvertedEmployeeId);
        var moved = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        Assert.Equal(agreement.Id, moved.Id);
        Assert.Equal(employee.Id, moved.EmployeeId);
        Assert.Equal(id, moved.CandidateId);
        Assert.Equal(ContractStatus.Sent, moved.Status);

        var listed = (await admin.GetFromJsonAsync<List<ContractResponse>>(ContractsUrl(employee.Id)))!;
        var shown = Assert.Single(listed);
        Assert.Equal(agreement.Id, shown.Id);
        Assert.Equal(ContractStatus.Sent, shown.Status);

        var logs = await factory.AuditLogsAsync(id);
        var conversion = logs[^1];
        Assert.Equal(CandidateAuditActions.ConvertedToEmployee, conversion.Action);
        Assert.Equal("ContractReady", conversion.FromStatus);
        Assert.Equal("Active", conversion.ToStatus);
        Assert.Equal(employee.Id.ToString(), conversion.Reason);
        var contractAudit = (await factory.ContractAuditAsync(agreement.Id)).Last();
        Assert.Equal(ContractAuditActions.AssignedToEmployee, contractAudit.Action);
        Assert.Equal("Sent", contractAudit.ToStatus);
        // The dashboard's activity feed orders by time: the conversion must be the latest event, never tied with the move.
        Assert.True(conversion.OccurredAt > contractAudit.OccurredAt);

        using var signed = await SignAsync(admin, agreement.Id, Pdf());
        Assert.Equal(HttpStatusCode.OK, signed.StatusCode);
        Assert.Equal(ContractStatus.Signed, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);

        // The candidate's link now shows nothing of the agreement.
        using var anonymous = factory.CreateClient();
        foreach (var route in new[] { "agreement", "agreement/pdf" })
        {
            using var response = await anonymous.GetAsync($"{PortalUrl}/{token}/{route}");
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains("no_agreement", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    [Trait("AC", "AC-13.7")]
    public async Task A_second_conversion_returns_409_and_leaves_the_agreement_and_status_alone()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractReadyAsync(admin);
        var employee = await ConvertAsync(admin, id);

        using var second = await PostConvertAsync(admin, id);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains("already been converted", await second.Content.ReadAsStringAsync());
        Assert.Equal(CandidateStatus.Active, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(employee.Id, Assert.Single(await factory.ContractsOfCandidateAsync(id)).EmployeeId);
        Assert.Single(await factory.EmployeesOfAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-13.7")]
    public async Task A_migrated_ready_for_activation_candidate_without_an_agreement_converts_to_an_active_candidate()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);

        var employee = await ConvertAsync(admin, id);

        Assert.Equal(CandidateStatus.Active, (await factory.CandidateAsync(id)).Status);
        Assert.Empty(await factory.ContractsOfCandidateAsync(id));
        Assert.Empty(await factory.ContractsOfAsync(employee.Id));
    }

    [Fact]
    public async Task Converting_waits_for_the_row_lock_of_the_agreement()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractReadyAsync(admin);
        var agreement = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // KEY SHARE conflicts only with FOR UPDATE: the conversion's UPDATE of the contract (no key change) would pass
        // it, so only the handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contracts WHERE id = {agreement.Id} FOR KEY SHARE");

        var request = PostConvertAsync(admin, id);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The conversion finished while another transaction held the agreement's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
