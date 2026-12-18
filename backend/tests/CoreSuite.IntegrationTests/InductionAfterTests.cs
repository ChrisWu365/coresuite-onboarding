using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>After the induction: the candidate's summary and downloads, and what the admin sees (AC-16.13 to AC-16.16).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionAfterTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    // The completion emails these tests queue are sent here, so the next test's drain does not meet them.
    public Task DisposeAsync() => factory.DrainOutboxAsync();

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static string AdminPdfUrl(Guid id) => $"{CandidatesUrl}/{id}/hs-acknowledgement";

    [Fact]
    [Trait("AC", "AC-16.13")]
    public async Task A_finished_candidate_sees_the_summary_and_downloads_both_signed_documents()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InductedAsync(admin);
        using var client = factory.CreateClient();

        var summary = (await client.GetFromJsonAsync<CandidateSummaryResponse>($"{PortalUrl}/{token}/summary"))!;
        using var acknowledgement = await client.GetAsync(AcknowledgementUrl(token));
        using var agreement = await client.GetAsync(SignedUrl(token));

        Assert.Equal(CandidateStatus.ReadyForActivation, summary.Status);
        Assert.True(summary.HasSignedAgreement);
        Assert.True(summary.HasSignedHsAcknowledgement);
        Assert.Equal(HttpStatusCode.OK, acknowledgement.StatusCode);
        Assert.Equal("no-store", acknowledgement.Headers.CacheControl!.ToString());
        Assert.Equal("application/pdf", acknowledgement.Content.Headers.ContentType!.MediaType);
        Assert.Equal((await factory.InductionRowAsync(id))!.PdfSha256, Sha256(await acknowledgement.Content.ReadAsByteArrayAsync()));
        Assert.Equal(HttpStatusCode.OK, agreement.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-16.13")]
    public async Task A_candidate_at_step_3_has_no_acknowledgement_yet()
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();

        var summary = (await client.GetFromJsonAsync<CandidateSummaryResponse>($"{PortalUrl}/{token}/summary"))!;
        using var download = await client.GetAsync(AcknowledgementUrl(token));

        Assert.False(summary.HasSignedHsAcknowledgement);
        Assert.Equal("no_induction", await ForbiddenReasonAsync(download));
    }

    [Theory]
    [Trait("AC", "AC-16.13")]
    [InlineData(CandidateStatus.ContractReady, "no_induction")]
    [InlineData(CandidateStatus.Rejected, "closed")]
    public async Task The_acknowledgement_is_refused_to_a_candidate_who_has_not_signed(CandidateStatus status, string reason)
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.NewCandidateInAsync(admin, status);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(AcknowledgementUrl(token));

        Assert.Equal(reason, await ForbiddenReasonAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-16.13")]
    public async Task The_acknowledgement_is_found_by_token_only_and_is_the_candidates_own()
    {
        using var admin = await AdminAsync();
        var (firstId, first) = await factory.InductedAsync(admin);
        var (secondId, second) = await factory.InductedAsync(admin);
        using var client = factory.CreateClient();

        var firstPdf = await client.GetByteArrayAsync(AcknowledgementUrl(first));
        var secondPdf = await client.GetByteArrayAsync(AcknowledgementUrl(second));

        Assert.Equal((await factory.InductionRowAsync(firstId))!.PdfSha256, Sha256(firstPdf));
        Assert.Equal((await factory.InductionRowAsync(secondId))!.PdfSha256, Sha256(secondPdf));
        Assert.NotEqual(Sha256(firstPdf), Sha256(secondPdf));
    }

    [Fact]
    [Trait("AC", "AC-16.14")]
    public async Task The_admin_sees_the_induction_the_outcome_per_version_the_history_and_the_filter()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        await MandatoryDocumentAsync(admin, title);
        var (id, token) = await factory.ContractSignedAsync(admin);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var row = (await factory.InductionRowAsync(id))!;

        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        using var pdf = await admin.GetAsync(AdminPdfUrl(id));
        var list = (await admin.GetFromJsonAsync<List<CandidateSummary>>($"{CandidatesUrl}?status=ReadyForActivation"))!;

        Assert.Equal(CandidateStatus.ReadyForActivation, detail.Status);
        var induction = detail.Induction!;
        Assert.Equal((row.SignedAt, row.SignedAtNz, Masked.Ip(Ip), Masked.UserAgent("TestAgent/1.0")), (induction.SignedAt, induction.SignedAtNz, induction.IpAddressMasked, induction.UserAgentMasked));
        Assert.Equal((SignatureMethod.Typed, row.PdfSha256, row.DocumentId), (induction.Method, induction.PdfSha256, induction.DocumentId));
        var mine = detail.HsDocuments.Single(item => item.Title == title);
        Assert.Equal((HsCompletion.QuizPassed, 1), (mine.Completion, mine.QuizAttempts));
        Assert.NotNull(mine.CompletedAt);
        Assert.All(detail.HsDocuments, item => Assert.NotNull(item.Completion));
        Assert.Contains(detail.History, entry => entry.Action == CandidateAuditActions.HsQuizPassed);
        Assert.Contains(detail.History, entry => entry.Action == CandidateAuditActions.InductionSigned && entry.ToStatus == "ReadyForActivation");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal(row.PdfSha256, Sha256(await pdf.Content.ReadAsByteArrayAsync()));
        Assert.Contains(list, candidate => candidate.Id == id);
    }

    [Fact]
    [Trait("AC", "AC-16.14")]
    public async Task A_candidate_who_has_not_signed_has_no_induction_block()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);

        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;

        Assert.Null(detail.Induction);
    }

    [Fact]
    [Trait("AC", "AC-16.15")]
    public async Task A_candidate_ready_for_activation_activates_and_keeps_the_induction_records()
    {
        using var admin = await AdminAsync();
        // A mandatory document of its own, so the invite locks at least one version whatever the shared database holds.
        await MandatoryDocumentAsync(admin, NewTitle());
        var (id, _) = await factory.InductedAsync(admin);

        var employee = await ActivateOkAsync(admin, id);

        Assert.NotEqual(Guid.Empty, employee.Id);
        Assert.Equal(CandidateStatus.Active, (await factory.CandidateAsync(id)).Status);
        Assert.NotNull(await factory.InductionRowAsync(id));
        Assert.NotEmpty(await factory.LockedRowsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-16.16")]
    public async Task The_admin_download_needs_a_signed_in_admin_and_a_candidate_who_signed()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        var (unsigned, _) = await factory.ContractSignedAsync(admin);
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        using var noSession = await anonymous.GetAsync(AdminPdfUrl(id));
        using var forbidden = await staff.GetAsync(AdminPdfUrl(id));
        using var notSigned = await admin.GetAsync(AdminPdfUrl(unsigned));
        using var unknown = await admin.GetAsync(AdminPdfUrl(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Unauthorized, noSession.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notSigned.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }
}
