using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the portal shows after the details are in: the summary, the agreement at step 2 and its unsigned draft.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatePortalAgreementTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-13.17")]
    public async Task A_contract_ready_candidate_reads_the_agreement_and_downloads_the_unsigned_draft()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        using var client = factory.CreateClient();

        var agreement = (await client.GetFromJsonAsync<CandidateAgreementResponse>($"{PortalUrl}/{token}/agreement"))!;
        using var pdf = await client.GetAsync($"{PortalUrl}/{token}/agreement/pdf");

        var detail = await admin.GetFromJsonAsync<Modules.Hr.Features.Candidates.CandidateDetail>($"{CandidatesUrl}/{id}");
        Assert.Equal(detail!.ContractTemplate!.Title, agreement.Title);
        Assert.Equal("Site Manager", agreement.JobRole);
        Assert.Equal(25.5m, agreement.PayRate);
        Assert.Equal(FutureStartDate, agreement.StartDate);
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        Assert.Equal(FakePdfConverter.Output, await pdf.Content.ReadAsStringAsync());
        Assert.Equal("no-store", pdf.Headers.CacheControl!.ToString());
    }

    [Fact]
    [Trait("AC", "AC-13.17")]
    public async Task The_draft_is_the_candidates_own_agreement_never_another_ones()
    {
        using var admin = await AdminAsync();
        var (_, first) = await factory.ContractReadyAsync(admin);
        var (_, second) = await factory.ContractReadyAsync(admin);
        using var client = factory.CreateClient();

        using var one = await client.GetAsync($"{PortalUrl}/{first}/agreement/pdf");
        using var two = await client.GetAsync($"{PortalUrl}/{second}/agreement/pdf");
        using var other = await client.GetAsync($"{PortalUrl}/{first}x/agreement/pdf");

        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        Assert.Equal(HttpStatusCode.OK, two.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }

    [Theory]
    [Trait("AC", "AC-13.17")]
    [InlineData("agreement")]
    [InlineData("agreement/pdf")]
    public async Task An_unknown_token_is_a_404(string route)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{PortalUrl}/{Guid.NewGuid():N}/{route}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [Trait("AC", "AC-13.17")]
    [InlineData(CandidateStatus.Invited, "no_agreement")]
    [InlineData(CandidateStatus.PendingReview, "no_agreement")]
    [InlineData(CandidateStatus.ReadyForActivation, "no_agreement")]
    [InlineData(CandidateStatus.Rejected, "closed")]
    public async Task A_candidate_without_a_generated_agreement_gets_403(CandidateStatus status, string reason)
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.NewCandidateInAsync(admin, status);
        using var client = factory.CreateClient();

        using var terms = await client.GetAsync($"{PortalUrl}/{token}/agreement");
        using var pdf = await client.GetAsync($"{PortalUrl}/{token}/agreement/pdf");

        Assert.Equal(reason, await ForbiddenReasonAsync(terms));
        Assert.Equal(reason, await ForbiddenReasonAsync(pdf));
    }

    [Fact]
    [Trait("AC", "AC-13.16")]
    public async Task The_summary_is_read_only_after_submitting_and_edits_are_locked()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        using var client = factory.CreateClient();

        var summary = (await client.GetFromJsonAsync<CandidateSummaryResponse>($"{PortalUrl}/{token}/summary"))!;
        using var form = await client.GetAsync($"{PortalUrl}/{token}");
        using var edit = await PutStepAsync(client, token, "identity", ValidIdentity);

        Assert.Equal(CandidateStatus.PendingReview, summary.Status);
        Assert.Equal("locked", await ForbiddenReasonAsync(form));
        Assert.Equal("locked", await ForbiddenReasonAsync(edit));
        Assert.Equal(CandidateStatus.PendingReview, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-13.17")]
    public async Task A_contract_ready_candidate_has_the_summary_but_cannot_edit_or_submit_again()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        using var client = factory.CreateClient();

        var summary = (await client.GetFromJsonAsync<CandidateSummaryResponse>($"{PortalUrl}/{token}/summary"))!;
        using var edit = await PutStepAsync(client, token, "identity", ValidIdentity);
        using var again = await PostSubmitAsync(client, token);

        Assert.Equal(CandidateStatus.ContractReady, summary.Status);
        Assert.DoesNotContain(summary.Documents, document => document.DocumentTypeCode == "EmploymentContracts");
        Assert.Equal("locked", await ForbiddenReasonAsync(edit));
        Assert.Equal("locked", await ForbiddenReasonAsync(again));
        Assert.Single(await factory.ContractsOfCandidateAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-13.18")]
    public async Task An_expired_contract_ready_link_shows_the_expired_page_and_the_resend_works()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: false, email);
        using var client = factory.CreateClient();
        (await PostSubmitAsync(client, token)).Dispose();
        await factory.ExpireLinkAsync(id);
        var sent = factory.EmailSender.Sent.Count;

        using var form = await client.GetAsync($"{PortalUrl}/{token}");
        using var terms = await client.GetAsync($"{PortalUrl}/{token}/agreement");
        using var summary = await client.GetAsync($"{PortalUrl}/{token}/summary");
        using var resend = await client.PostAsync($"{PortalUrl}/{token}/resend-link", null);

        Assert.Equal("expired", await ForbiddenReasonAsync(form));
        Assert.Equal("expired", await ForbiddenReasonAsync(terms));
        Assert.Equal("expired", await ForbiddenReasonAsync(summary));
        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        var mail = Assert.Single(factory.EmailSender.Sent.Skip(sent));
        Assert.Equal(email, mail.To);
        var newToken = mail.Body[(mail.Body.IndexOf("/onboard/", StringComparison.Ordinal) + "/onboard/".Length)..].Split(['\n', ' '])[0];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{PortalUrl}/{newToken}/agreement")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{PortalUrl}/{token}/agreement")).StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-13.18")]
    public async Task A_contract_ready_link_that_still_works_is_not_replaced_by_the_resend()
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.ContractReadyAsync(admin);
        using var client = factory.CreateClient();

        using var resend = await client.PostAsync($"{PortalUrl}/{token}/resend-link", null);

        await AssertFieldErrorAsync(resend, HttpStatusCode.Conflict, "token", "The current link has not expired yet.");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{PortalUrl}/{token}/agreement")).StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-13.5")]
    public async Task The_admin_can_issue_a_new_link_in_contract_ready_and_it_opens_step_2()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        using var client = factory.CreateClient();

        using var response = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/link", new { sendEmail = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<Modules.Hr.Features.Candidates.CandidateLinkResponse>())!;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{PortalUrl}/{TokenOf(link)}/agreement")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{PortalUrl}/{token}/agreement")).StatusCode);
    }
}
