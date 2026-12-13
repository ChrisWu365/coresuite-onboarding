using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.InductionKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Simultaneous activations, and the row locks of the activation: the candidate's agreement and the H&amp;S document rows.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateActivationLockTests(ApiFactory factory)
{
    private const int Rounds = 5;

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-17.7")]
    public async Task Two_activations_at_the_same_moment_create_exactly_one_employee_and_both_answer_with_it()
    {
        using var admin = await AdminAsync();
        using var secondAdmin = await AdminAsync();
        // Repeated because the order of two simultaneous requests is not ours to choose.
        for (var round = 0; round < Rounds; round++)
        {
            var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);

            var activating = PostActivateAsync(admin, id);
            var alsoActivating = PostActivateAsync(secondAdmin, id);
            using var first = await activating;
            using var second = await alsoActivating;

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK], [first.StatusCode, second.StatusCode]);
            var employee = Assert.Single(await factory.EmployeesOfAsync(id));
            Assert.Equal(employee.Id, (await factory.CandidateAsync(id)).ConvertedEmployeeId);
            Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.Activated], await factory.AuditActionsAsync(id));
            Assert.Single(await factory.ActivationAuditAsync(employee.Id));
        }
    }

    [Fact]
    [Trait("AC", "AC-17.3")]
    public async Task Activating_waits_for_the_row_lock_of_the_agreement()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var agreement = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // KEY SHARE conflicts only with FOR UPDATE: the activation's UPDATE of the contract (no key change) would pass it,
        // so only the handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contracts WHERE id = {agreement.Id} FOR KEY SHARE");

        var request = PostActivateAsync(admin, id);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The activation finished while another transaction held the agreement's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-17.5")]
    public async Task Activating_waits_for_the_row_lock_of_an_h_and_s_document_it_assigns()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        var added = await MandatoryDocumentAsync(admin, NewTitle());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // NO KEY UPDATE conflicts with the handler's FOR UPDATE but not with the key share the acknowledgement's foreign key
        // takes, so only the handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.hs_documents WHERE id = {added.Id} FOR NO KEY UPDATE");

        var request = PostActivateAsync(admin, id);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The activation finished while another transaction held the document's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var employee = Assert.Single(await factory.EmployeesOfAsync(id));
        Assert.Equal(HsAcknowledgementStatus.Pending, Assert.Single(await factory.AcksOfAsync(added.Id, employee.Id)).Status);
        await factory.DrainOutboxAsync();
    }
}
