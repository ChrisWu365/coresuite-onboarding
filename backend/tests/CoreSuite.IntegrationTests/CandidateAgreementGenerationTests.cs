using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The agreement is generated at the candidate's submission (review off) or at the admin's approval (review on).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateAgreementGenerationTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<string> ContentOfAsync(HttpClient admin, Guid documentId) =>
        await admin.GetStringAsync($"{DocumentsUrl}/{documentId}/content");

    [Fact]
    [Trait("AC", "AC-13.8")]
    public async Task Submitting_without_a_review_generates_the_agreement_in_one_transaction()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: false);
        using var anonymous = factory.CreateClient();
        var conversions = factory.PdfConverter.Received.Count;

        using var response = await PostSubmitAsync(anonymous, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var submitted = (await response.Content.ReadFromJsonAsync<CandidateSubmittedResponse>())!;
        Assert.Equal(CandidateStatus.ContractReady, submitted.Status);
        // The merge carried the candidate's details and the agreement's terms.
        var merged = Assert.Single(factory.PdfConverter.Received.Skip(conversions));
        var text = ContractTemplateKit.TextOf(merged);
        Assert.Contains("Jane Quinn Doe", text);
        Assert.Contains("Site Manager at $25.50", text);
        // The contract: linked to the candidate, no employee, Sent, no sign-by date.
        var contract = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        Assert.Equal((id, null, ContractStatus.Sent), (contract.CandidateId!.Value, contract.EmployeeId, contract.Status));
        Assert.Null(contract.ExpiresOn);
        Assert.NotNull(contract.SentAt);
        // The stored file is the converter's PDF, owned by the candidate.
        var document = Assert.Single(await factory.DocumentsOfAsync(id), row => row.DocumentTypeId == DocumentTypeIds.EmploymentContracts);
        Assert.Equal(contract.UnsignedDocumentId, document.Id);
        Assert.Equal("application/pdf", document.ContentType);
        Assert.Equal(FakePdfConverter.Output, await ContentOfAsync(admin, document.Id));
        // The audit rows: the submission, the move to ContractReady, and the contract's creation and sending.
        var candidateActions = await factory.AuditActionsAsync(id);
        Assert.Equal(
            [CandidateAuditActions.Submitted, CandidateAuditActions.AgreementGenerated], candidateActions.TakeLast(2));
        var logs = await factory.AuditLogsAsync(id);
        Assert.Equal(("DetailsSubmitted", "ContractReady"), (logs[^1].FromStatus!, logs[^1].ToStatus!));
        var contractLogs = await factory.AuditLogsAsync(contract.Id);
        Assert.Equal([ContractAuditActions.Created, ContractAuditActions.Sent], contractLogs.Select(log => log.Action));
        Assert.Equal(AuditLog.CandidateActor, contractLogs[0].Actor);
    }

    [Fact]
    [Trait("AC", "AC-13.9")]
    public async Task A_converter_failure_at_submit_is_a_502_and_changes_nothing_and_submitting_again_works()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: false);
        using var anonymous = factory.CreateClient();
        var filesBefore = factory.StoredFiles();
        var auditBefore = await factory.AuditActionsAsync(id);

        using var failed = await factory.WithFailingConverterAsync(() => PostSubmitAsync(anonymous, token));

        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.Invited, row.Status);
        Assert.Null(row.SubmittedAt);
        Assert.Empty(await factory.ContractsOfCandidateAsync(id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal(auditBefore, await factory.AuditActionsAsync(id));

        using var again = await PostSubmitAsync(anonymous, token);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Single(await factory.ContractsOfCandidateAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-13.10")]
    public async Task Incomplete_details_are_a_400_naming_the_first_missing_field_and_nothing_is_generated()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();

        using var response = await PostSubmitAsync(anonymous, TokenOf(created));

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "legalFirstName", "Legal first name is required.");
        Assert.Empty(await factory.ContractsOfCandidateAsync(created.Candidate.Id));
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(created.Candidate.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-13.15")]
    public async Task Two_submits_at_the_same_moment_generate_once()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: false);
        using var anonymous = factory.CreateClient();

        var responses = await Task.WhenAll(PostSubmitAsync(anonymous, token), PostSubmitAsync(anonymous, token));
        foreach (var response in responses)
        {
            response.Dispose();
        }

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Forbidden);
        Assert.Single(await factory.ContractsOfCandidateAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-13.11")]
    public async Task With_a_review_the_candidate_waits_in_pending_review_and_no_contract_exists()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: true);
        using var anonymous = factory.CreateClient();
        var conversions = factory.PdfConverter.Received.Count;

        using var response = await PostSubmitAsync(anonymous, token);

        Assert.Equal(CandidateStatus.PendingReview, (await response.Content.ReadFromJsonAsync<CandidateSubmittedResponse>())!.Status);
        Assert.Empty(await factory.ContractsOfCandidateAsync(id));
        Assert.Equal(conversions, factory.PdfConverter.Received.Count);
        var summary = await anonymous.GetAsync($"{PortalUrl}/{token}/summary");
        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
        Assert.Contains("\"status\":\"PendingReview\"", await summary.Content.ReadAsStringAsync());
    }
}
