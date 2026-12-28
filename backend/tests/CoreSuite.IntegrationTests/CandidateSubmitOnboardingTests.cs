using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Submitting what the wizard stored: complete data submits, anything missing is a 400 naming the first missing field.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateSubmitOnboardingTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Fact]
    [Trait("AC", "AC-10.7")]
    public async Task A_candidate_with_every_step_and_the_proof_submits_with_no_request_body()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        await CompleteWizardAsync(client, token);

        using var response = await PostSubmitAsync(client, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Without a review the agreement is generated in the same request.
        Assert.Equal(CandidateStatus.ContractReady, (await response.Content.ReadFromJsonAsync<CandidateSubmittedResponse>())!.Status);
        Assert.Equal(CandidateStatus.ContractReady, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(CandidateAuditActions.AgreementGenerated, (await factory.AuditActionsAsync(id))[^1]);
    }

    [Fact]
    [Trait("AC", "AC-10.7")]
    public async Task A_body_sent_with_the_submit_is_ignored()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        await CompleteWizardAsync(client, token);

        using var response = await client.PostAsJsonAsync($"{PortalUrl}/{token}/submit", new { phone = "changed", dateOfBirth = "1970-01-01" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.Equal("021 555 0100", row.Phone);
        Assert.Equal(new DateOnly(1990, 5, 17), row.DateOfBirth);
    }

    [Theory]
    [Trait("AC", "AC-10.7")]
    [Trait("AC", "AC-10.10")]
    [InlineData(0, false, "legalFirstName")]
    [InlineData(1, false, "workRightsStatus")]
    [InlineData(2, false, "rightToWorkDocument")]
    [InlineData(2, true, "irdNumber")]
    [InlineData(3, true, "health")]
    public async Task Submitting_with_a_step_missing_returns_400_naming_the_first_missing_field(int stepsSaved, bool proofUploaded, string firstMissing)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        foreach (var (route, body) in ValidSteps.Take(stepsSaved))
        {
            using var saved = await PutStepAsync(client, token, route, body);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        if (proofUploaded)
        {
            await UploadAsync(client, token, Pdf(), DocumentTypeIds.RightToWork);
        }

        using var response = await PostSubmitAsync(client, token);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, firstMissing, (await ReadMessageAsync(response, firstMissing)));
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);
        Assert.DoesNotContain(CandidateAuditActions.Submitted, await factory.AuditActionsAsync(id));
    }

    private static async Task<string> ReadMessageAsync(HttpResponseMessage response, string field)
    {
        using var problem = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.GetProperty("errors").GetProperty(field)[0].GetString()!;
    }

    [Fact]
    [Trait("AC", "AC-10.7")]
    [Trait("AC", "AC-10.10")]
    public async Task Every_step_saved_but_no_proof_names_the_document()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        foreach (var (route, body) in ValidSteps)
        {
            using var saved = await PutStepAsync(client, token, route, body);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        using var response = await PostSubmitAsync(client, token);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "rightToWorkDocument", "A right-to-work document is required.");
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-10.3")]
    [Trait("AC", "AC-10.7")]
    public async Task A_legacy_candidate_sent_back_for_changes_must_complete_the_new_steps_before_resubmitting()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin, requireReview: true);
        var id = created.Candidate.Id;
        var token = string.Empty;
        await ChangeAsync(factory, id, candidate =>
        {
            candidate.FillAndSubmit(DateTimeOffset.UtcNow);
            token = candidate.RequestChanges("Please redo.", DateTimeOffset.UtcNow);
        });
        await factory.StripWizardDetailsAsync(id);
        using var client = factory.CreateClient();

        using var refused = await PostSubmitAsync(client, token);
        await CompleteWizardAsync(client, token);
        using var accepted = await PostSubmitAsync(client, token);

        await AssertFieldErrorAsync(refused, HttpStatusCode.BadRequest, "legalFirstName", "Legal first name is required.");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(CandidateStatus.PendingReview, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-10.6")]
    public async Task Uploading_the_proof_with_an_expired_or_locked_link_is_refused_like_every_other_upload()
    {
        var (expiredId, expiredToken) = await NewCandidateAsync();
        var (lockedId, lockedToken) = await NewCandidateAsync();
        await factory.ExpireLinkAsync(expiredId);
        await factory.MoveToAsync(lockedId, CandidateStatus.PendingReview);
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var expired = await PostUploadAsync(client, expiredToken, Pdf(), DocumentTypeIds.RightToWork);
        using var locked = await PostUploadAsync(client, lockedToken, Pdf(), DocumentTypeIds.RightToWork);

        Assert.Equal("expired", await ForbiddenReasonAsync(expired));
        Assert.Equal("locked", await ForbiddenReasonAsync(locked));
        Assert.Empty(await factory.DocumentsOfAsync(expiredId));
        Assert.Empty(await factory.DocumentsOfAsync(lockedId));
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-10.6")]
    public async Task A_replaced_link_returns_404_for_every_step_and_the_old_link_changes_nothing()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var oldToken = TokenOf(created);
        using var regenerated = await admin.PostAsJsonAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", new { sendEmail = false });
        Assert.Equal(HttpStatusCode.OK, regenerated.StatusCode);
        using var client = factory.CreateClient();

        foreach (var (route, body) in ValidSteps)
        {
            using var step = await PutStepAsync(client, oldToken, route, body);
            Assert.Equal(HttpStatusCode.NotFound, step.StatusCode);
        }

        using var upload = await PostUploadAsync(client, oldToken, Pdf(), DocumentTypeIds.RightToWork);
        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        Assert.Null((await factory.CandidateAsync(created.Candidate.Id)).LegalFirstName);
    }
}
