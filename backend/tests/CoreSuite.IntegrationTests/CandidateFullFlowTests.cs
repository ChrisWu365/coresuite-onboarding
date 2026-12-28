using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetAgreement;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The whole candidate journey through the HTTP API only, from the invitation through review and signing to the activation.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateFullFlowTests(ApiFactory factory)
{
    private const string Reason = "Phone number is missing a digit.";

    private static readonly object CorrectedIdentity = new
    {
        legalFirstName = "Jane",
        legalLastName = "Doe",
        dateOfBirth = "1990-05-17",
        address = "1 Queen Street, Auckland",
        phone = "021 555 0111",
        emergencyContactName = "Alex Doe",
        emergencyContactRelationship = "Partner",
        emergencyContactPhone = "021 555 0199",
    };

    private static async Task OkAsync(Task<HttpResponseMessage> request, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await request;
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-13.5")]
    [Trait("AC", "AC-13.12")]
    [Trait("AC", "AC-13.14")]
    [Trait("AC", "AC-13.23")]
    [Trait("AC", "AC-17.3")]
    [Trait("AC", "AC-17.7")]
    public async Task A_candidate_goes_from_invitation_through_review_with_changes_to_the_agreement()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var anonymous = factory.CreateClient();
        var created = await CreateAsync(admin, fullName: "Aroha Ngata", requireReview: true);
        var id = created.Candidate.Id;
        var token = TokenOf(created);

        await UploadAsync(anonymous, token, Pdf(), DocumentTypeIds.IdDocs);
        await CompleteWizardAsync(anonymous, token);
        await OkAsync(PostSubmitAsync(anonymous, token));
        await OkAsync(PostReviewAsync(admin, id, RequestChanges, new { reason = Reason }));
        // The request for changes emailed a new link; the old one is dead.
        token = factory.EmailedTokens(created.Candidate.Email)[^1];
        await OkAsync(PutStepAsync(anonymous, token, "identity", CorrectedIdentity));
        await OkAsync(PostSubmitAsync(anonymous, token));
        using var approved = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = 27.5m });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var approval = (await approved.Content.ReadFromJsonAsync<ApproveResponse>())!;
        var newToken = approval.SubmissionUrl[(approval.SubmissionUrl.LastIndexOf('/') + 1)..];

        var detail = approval.Candidate;
        Assert.Equal(CandidateStatus.ContractReady, detail.Status);
        Assert.True(detail.PayRateSet);
        Assert.Equal("021 555 0111", detail.Phone);
        Assert.Null(detail.ReviewNote);
        var agreement = Assert.IsType<CandidateAgreement>(detail.Agreement);
        Assert.Equal(ContractStatus.Sent, agreement.Status);
        Assert.Equal(["EmploymentContracts", "IdDocs", "RightToWork"], detail.Documents.Select(document => document.DocumentTypeCode).Order(StringComparer.Ordinal));

        var adminActor = detail.History[0].Actor;
        Assert.True(Guid.TryParse(adminActor, out _));
        (string Action, string? From, string? To, string? Reason, string Actor)[] expected =
        [
            (CandidateAuditActions.Created, null, "Invited", null, adminActor),
            (CandidateAuditActions.DocumentUploaded, null, null, "IdDocs", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "Identity", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "RightToWork", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "TaxAndBank", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "Health", AuditLog.CandidateActor),
            (CandidateAuditActions.DocumentUploaded, null, null, "RightToWork", AuditLog.CandidateActor),
            (CandidateAuditActions.Submitted, "Invited", "DetailsSubmitted", null, AuditLog.CandidateActor),
            (CandidateAuditActions.ReviewRequested, "DetailsSubmitted", "PendingReview", null, AuditLog.CandidateActor),
            (CandidateAuditActions.ChangesRequested, "PendingReview", "Invited", Reason, adminActor),
            (CandidateAuditActions.StepSaved, null, null, "Identity", AuditLog.CandidateActor),
            (CandidateAuditActions.Submitted, "Invited", "DetailsSubmitted", null, AuditLog.CandidateActor),
            (CandidateAuditActions.ReviewRequested, "DetailsSubmitted", "PendingReview", null, AuditLog.CandidateActor),
            (CandidateAuditActions.Approved, "PendingReview", "ContractReady", "Pay rate changed.", adminActor),
        ];
        Assert.Equal(expected, detail.History.Select(entry => (entry.Action, entry.FromStatus, entry.ToStatus, entry.Reason, entry.Actor)));
        Assert.Equal(expected.Select(entry => entry.Action), await factory.AuditActionsAsync(id));

        // The old link is dead, the new one shows step 2.
        using var oldLink = await anonymous.GetAsync($"{PortalUrl}/{token}");
        Assert.Equal(HttpStatusCode.NotFound, oldLink.StatusCode);
        var terms = (await anonymous.GetFromJsonAsync<CandidateAgreementResponse>($"{PortalUrl}/{newToken}/agreement"))!;
        Assert.Equal(27.5m, terms.PayRate);
        Assert.Equal("Site Manager", terms.JobRole);

        // The record has moved on: no further decision is accepted.
        await OkAsync(PostReviewAsync(admin, id, RequestChanges, new { reason = Reason }), HttpStatusCode.Conflict);
        Assert.Equal(expected.Length, (await factory.AuditActionsAsync(id)).Count);

        // The candidate signs the agreement and the induction (Slice 14, 16); HR then activates the worker (AC-17.3).
        (await factory.SignOkAsync(newToken, await factory.LegalNameAsync(id))).Dispose();
        (await factory.SignInductionOkAsync(newToken, id)).Dispose();
        var employee = await ActivateOkAsync(admin, id);
        Assert.Equal(CandidateStatus.Active, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(employee.Id, Assert.Single(await factory.ContractsOfCandidateAsync(id)).EmployeeId);

        // A second activation answers with the same employee and writes nothing (AC-17.7).
        var auditBefore = (await factory.AuditActionsAsync(id)).Count;
        Assert.Equal(employee.Id, (await ActivateOkAsync(admin, id)).Id);
        var after = await factory.AuditActionsAsync(id);
        Assert.Equal(CandidateAuditActions.Activated, after[^1]);
        Assert.Equal(auditBefore, after.Count);
    }
}
