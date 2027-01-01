using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>"Approve and generate contract": the admin's side of the review branch, and the agreement as the admin sees it.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateApproveTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<string> ContentOfAsync(HttpClient admin, Guid documentId) =>
        await admin.GetStringAsync($"{DocumentsUrl}/{documentId}/content");

    [Fact]
    [Trait("AC", "AC-13.12")]
    [Trait("AC", "AC-45.21")]
    public async Task Approving_generates_with_the_new_pay_rate_records_it_and_emails_a_new_link()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail();
        var (id, oldToken) = await factory.InviteAndFillAsync(admin, requireReview: true, email);
        using var anonymous = factory.CreateClient();
        (await PostSubmitAsync(anonymous, oldToken)).Dispose();
        var sentBefore = factory.EmailSender.Sent.Count;
        var conversions = factory.PdfConverter.Received.Count;

        using var response = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = 30m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var approval = (await response.Content.ReadFromJsonAsync<ApproveResponse>())!;
        Assert.Equal(CandidateStatus.ContractReady, approval.Candidate.Status);
        Assert.True(approval.Candidate.PayRateSet);
        Assert.Equal(LinkEmailResult.Sent, approval.Email);
        Assert.Contains("Site Manager at $30.00", ContractTemplateKit.TextOf(Assert.Single(factory.PdfConverter.Received.Skip(conversions))));
        Assert.Equal(FakePdfConverter.Output, await ContentOfAsync(admin, approval.Candidate.Agreement!.Document.Id));
        var mail = Assert.Single(factory.EmailSender.Sent.Skip(sentBefore));
        Assert.Equal(email, mail.To);
        Assert.Equal("Your employment agreement is ready", mail.Subject);
        Assert.StartsWith(ApiFactory.SpaOrigin + "/onboard/", approval.SubmissionUrl);
        Assert.Contains(approval.SubmissionUrl, mail.Body);
        var approved = (await factory.AuditLogsAsync(id))[^1];
        Assert.Equal((CandidateAuditActions.Approved, "PendingReview", "ContractReady"), (approved.Action, approved.FromStatus, approved.ToStatus));
        Assert.Equal("Pay rate changed from $25.50 to $30.00.", approved.Reason);
        // The old link stopped working, the new one opens step 2.
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{PortalUrl}/{oldToken}/summary")).StatusCode);
        var newToken = approval.SubmissionUrl[(approval.SubmissionUrl.LastIndexOf('/') + 1)..];
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"{PortalUrl}/{newToken}/agreement")).StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-13.12")]
    public async Task Approving_without_a_body_keeps_the_rate_and_an_email_failure_does_not_undo_the_approval()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: true);
        using var anonymous = factory.CreateClient();
        (await PostSubmitAsync(anonymous, token)).Dispose();
        factory.EmailSender.BeforeSend = () => throw new InvalidOperationException("The mail server refused the message.");

        ApproveResponse approval;
        try
        {
            using var response = await admin.PostAsync($"{CandidatesUrl}/{id}/approve", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            approval = (await response.Content.ReadFromJsonAsync<ApproveResponse>())!;
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        Assert.Equal(LinkEmailResult.Failed, approval.Email);
        Assert.NotNull(approval.EmailProblem);
        Assert.DoesNotContain("Exception", approval.EmailProblem, StringComparison.Ordinal);
        Assert.StartsWith(ApiFactory.SpaOrigin + "/onboard/", approval.SubmissionUrl);
        Assert.True(approval.Candidate.PayRateSet);
        Assert.Equal(CandidateStatus.ContractReady, (await factory.CandidateAsync(id)).Status);
        Assert.Null((await factory.AuditLogsAsync(id))[^1].Reason);
    }

    [Fact]
    [Trait("AC", "AC-13.13")]
    public async Task A_converter_failure_at_approval_is_a_502_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: true);
        using var anonymous = factory.CreateClient();
        (await PostSubmitAsync(anonymous, token)).Dispose();
        var filesBefore = factory.StoredFiles();
        var auditBefore = await factory.AuditActionsAsync(id);
        var attempts = factory.EmailSender.Attempts;

        using var failed = await factory.WithFailingConverterAsync(
            () => admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = 31m }));

        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.PendingReview, row.Status);
        Assert.Equal(25.5m, row.PayRate);
        Assert.Empty(await factory.ContractsOfCandidateAsync(id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal(auditBefore, await factory.AuditActionsAsync(id));
        Assert.Equal(attempts, factory.EmailSender.Attempts);
        // The old link still works: nothing was issued.
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"{PortalUrl}/{token}/summary")).StatusCode);
    }

    [Theory]
    [Trait("AC", "AC-13.15")]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task An_invalid_pay_rate_at_approval_is_a_400(int rate)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);

        using var response = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = rate });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("payRate", await response.Content.ReadAsStringAsync());
        Assert.Equal(CandidateStatus.PendingReview, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-13.15")]
    public async Task Approving_a_candidate_who_is_not_in_review_is_a_409_and_an_unknown_one_a_404()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractReadyAsync(admin);

        using var conflict = await PostReviewAsync(admin, id, Approve, null);
        using var missing = await PostReviewAsync(admin, Guid.NewGuid(), Approve, null);

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Single(await factory.ContractsOfCandidateAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-13.19")]
    public async Task A_candidates_agreement_cannot_be_sent_cancelled_or_signed_through_the_employee_contract_routes()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractReadyAsync(admin);
        var contract = Assert.Single(await factory.ContractsOfCandidateAsync(id));

        using var send = await admin.PostAsJsonAsync($"/api/admin/contracts/{contract.Id}/send", new { });
        using var cancel = await admin.PostAsync($"/api/admin/contracts/{contract.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, send.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        Assert.Equal(ContractStatus.Sent, Assert.Single(await factory.ContractsOfCandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-13.19")]
    public async Task An_admin_upload_cannot_replace_the_generated_agreement()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractReadyAsync(admin);

        using var response = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.EmploymentContracts);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        Assert.Equal(FakePdfConverter.Output, await ContentOfAsync(admin, detail.Agreement!.Document.Id));
    }

    [Fact]
    [Trait("AC", "AC-13.12")]
    public async Task An_agreement_document_an_admin_added_in_review_is_replaced_by_the_generated_one()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: true);
        using var anonymous = factory.CreateClient();
        (await PostSubmitAsync(anonymous, token)).Dispose();
        using var upload = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.EmploymentContracts);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);

        using var response = await PostReviewAsync(admin, id, Approve, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = Assert.Single(await factory.DocumentsOfAsync(id), row => row.DocumentTypeId == DocumentTypeIds.EmploymentContracts);
        Assert.Equal(FakePdfConverter.Output, await ContentOfAsync(admin, document.Id));
        Assert.Equal(document.Id, Assert.Single(await factory.ContractsOfCandidateAsync(id)).UnsignedDocumentId);
    }

    [Fact]
    [Trait("AC", "AC-13.19")]
    public async Task The_detail_shows_the_agreement_with_its_contract_status()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractReadyAsync(admin);

        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;

        var agreement = Assert.IsType<CandidateAgreement>(detail.Agreement);
        Assert.Equal(ContractStatus.Sent, agreement.Status);
        Assert.Equal(detail.ContractTemplate!.Title, agreement.Title);
        Assert.Equal(DocumentTypeIds.EmploymentContracts, agreement.Document.DocumentTypeId);
        Assert.Equal(CandidateStatus.ContractReady, detail.Status);
    }
}
