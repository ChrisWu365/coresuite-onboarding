using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The whole candidate journey through the HTTP API only, from the invitation to the employee.</summary>
[Collection(SharedApiDefinition.Name)]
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
    public async Task A_candidate_goes_from_invitation_through_review_with_changes_to_employee()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var anonymous = factory.CreateClient();
        var created = await CreateAsync(admin, fullName: "Aroha Ngata");
        var id = created.Candidate.Id;
        var token = TokenOf(created);

        await UploadAsync(anonymous, token, Pdf(), DocumentTypeIds.IdDocs);
        await CompleteWizardAsync(anonymous, token);
        await OkAsync(PostSubmitAsync(anonymous, token));
        await OkAsync(PostReviewAsync(admin, id, StartReview, null));
        await OkAsync(PostReviewAsync(admin, id, RequestChanges, new { reason = Reason }));
        await OkAsync(PutStepAsync(anonymous, token, "identity", CorrectedIdentity));
        await OkAsync(PostSubmitAsync(anonymous, token));
        await OkAsync(PostReviewAsync(admin, id, StartReview, null));
        await OkAsync(PostReviewAsync(admin, id, Approve, null));
        await OkAsync(PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.SignedContracts), HttpStatusCode.Created);
        var employee = await ConvertAsync(admin, id);

        // Final state of the candidate, as the admin detail shows it.
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        Assert.Equal(CandidateStatus.Approved, detail.Status);
        Assert.Equal(employee.Id, detail.ConvertedEmployeeId);
        Assert.Equal("021 555 0111", detail.Phone);
        Assert.Null(detail.ReviewNote);
        Assert.NotNull(detail.SubmittedAt);
        Assert.Equal(["IdDocs", "RightToWork", "SignedContracts"], detail.Documents.Select(document => document.DocumentTypeCode).Order(StringComparer.Ordinal));

        // The employee carries the candidate's identity and starts onboarding.
        var stored = Assert.Single(await factory.EmployeesOfAsync(id));
        Assert.Equal(employee.Id, stored.Id);
        Assert.Equal(id, employee.CandidateId);
        Assert.Equal("Aroha Ngata", stored.FullName);
        Assert.Equal(created.Candidate.Email, stored.Email);
        Assert.Equal("Site Manager", stored.PositionTitle);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, stored.LifecycleStatus);

        // Document ownership: the candidate's uploads (identity and proof of the right to work) and the administrator's all belong to the employee now,
        // and neither lost its candidate.
        var documents = await factory.DocumentsOfAsync(id);
        Assert.Equal(3, documents.Count);
        Assert.All(documents, document => Assert.Equal(id, document.CandidateId));
        Assert.All(documents, document => Assert.Equal(employee.Id, document.EmployeeId));

        // The complete history, oldest first: who did what and which status change it caused.
        var adminActor = detail.History[0].Actor;
        Assert.True(Guid.TryParse(adminActor, out _));
        (string Action, string? From, string? To, string? Reason, string Actor)[] expected =
        [
            (CandidateAuditActions.Created, null, "Draft", null, adminActor),
            (CandidateAuditActions.DocumentUploaded, null, null, "IdDocs", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "Identity", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "RightToWork", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "TaxAndBank", AuditLog.CandidateActor),
            (CandidateAuditActions.StepSaved, null, null, "Health", AuditLog.CandidateActor),
            (CandidateAuditActions.DocumentUploaded, null, null, "RightToWork", AuditLog.CandidateActor),
            (CandidateAuditActions.Submitted, "Draft", "Submitted", null, AuditLog.CandidateActor),
            (CandidateAuditActions.ReviewStarted, "Submitted", "PendingReview", null, adminActor),
            (CandidateAuditActions.ChangesRequested, "PendingReview", "ChangesRequested", Reason, adminActor),
            (CandidateAuditActions.StepSaved, null, null, "Identity", AuditLog.CandidateActor),
            (CandidateAuditActions.Submitted, "ChangesRequested", "Submitted", null, AuditLog.CandidateActor),
            (CandidateAuditActions.ReviewStarted, "Submitted", "PendingReview", null, adminActor),
            (CandidateAuditActions.Approved, "PendingReview", "Approved", null, adminActor),
            (CandidateAuditActions.DocumentUploaded, null, null, "SignedContracts", adminActor),
            (CandidateAuditActions.ConvertedToEmployee, null, null, employee.Id.ToString(), adminActor),
        ];
        Assert.Equal(expected, detail.History.Select(entry => (entry.Action, entry.FromStatus, entry.ToStatus, entry.Reason, entry.Actor)));
        Assert.Equal(detail.History.Select(entry => entry.OccurredAt).Order(), detail.History.Select(entry => entry.OccurredAt));
        Assert.Equal(expected.Select(entry => entry.Action), await factory.AuditActionsAsync(id));

        // The record is closed: the link is locked, and no further upload, decision or conversion is accepted.
        using var portal = await anonymous.GetAsync($"{PortalUrl}/{token}");
        Assert.Equal("locked", await ForbiddenReasonAsync(portal));
        await OkAsync(PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.HsDocs), HttpStatusCode.Conflict);
        await OkAsync(PostReviewAsync(admin, id, Reject, new { reason = Reason }), HttpStatusCode.Conflict);
        await OkAsync(PostConvertAsync(admin, id), HttpStatusCode.Conflict);
        Assert.Equal(expected.Length, (await factory.AuditActionsAsync(id)).Count);
    }
}
