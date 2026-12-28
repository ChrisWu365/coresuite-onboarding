using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Closing a candidate before the agreement is signed (slice 46).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateCloseTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ContractReady)]
    [Trait("AC", "AC-46.1")]
    public async Task A_candidate_who_has_not_signed_is_closed_with_the_reason_in_the_history(CandidateStatus status)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);

        using var response = await CloseAsync(admin, id, "  Position filled.  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = (await response.Content.ReadFromJsonAsync<CandidateDetail>())!;
        Assert.Equal(CandidateStatus.Closed, detail.Status);
        var entry = Assert.Single(detail.History, row => row.Action == CandidateAuditActions.Closed);
        Assert.Equal("Position filled.", entry.Reason);
        Assert.Equal(status.ToString(), entry.FromStatus);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    [Trait("AC", "AC-46.2")]
    public async Task A_blank_or_too_long_reason_is_refused_and_nothing_changes(string? reason)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);

        using var response = await CloseAsync(admin, id, reason ?? new string('x', 1001));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"reason\"", await response.Content.ReadAsStringAsync());
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-46.3")]
    public async Task Closing_a_contract_ready_candidate_cancels_the_agreement_and_keeps_its_file()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        await CompleteWizardAsync(anonymous, TokenOf(created));
        using (var submitted = await PostSubmitAsync(anonymous, TokenOf(created)))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        var id = created.Candidate.Id;
        var files = factory.StoredFiles().Count;

        using var response = await CloseAsync(admin, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = (await response.Content.ReadFromJsonAsync<CandidateDetail>())!;
        Assert.Equal(ContractStatus.Cancelled, detail.Agreement!.Status);
        Assert.Equal(files, factory.StoredFiles().Count);
        var contractRows = await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == detail.Agreement.ContractId && log.Action == ContractAuditActions.Cancelled).ToListAsync());
        var cancelled = Assert.Single(contractRows);
        Assert.Equal("Sent", cancelled.FromStatus);
        var closed = Assert.Single(await factory.AuditLogsAsync(id), log => log.Action == CandidateAuditActions.Closed);
        Assert.True(cancelled.OccurredAt > closed.OccurredAt);
    }

    [Fact]
    [Trait("AC", "AC-46.5")]
    public async Task The_email_of_a_closed_invited_candidate_can_be_invited_again()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail();
        var first = await CreateAsync(admin, email);
        using var anonymous = factory.CreateClient();
        var pdf = Pdf();
        var document = await UploadAsync(anonymous, TokenOf(first), pdf, DocumentTypeIds.IdDocs);
        using (var close = await CloseAsync(admin, first.Candidate.Id))
        {
            Assert.Equal(HttpStatusCode.OK, close.StatusCode);
        }

        var second = await CreateAsync(admin, email);

        Assert.NotEqual(first.Candidate.Id, second.Candidate.Id);
        var closed = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{first.Candidate.Id}"))!;
        Assert.Equal(CandidateStatus.Closed, closed.Status);
        Assert.Equal(document.Id, Assert.Single(closed.Documents).Id);
        Assert.Single(closed.History, row => row.Action == CandidateAuditActions.Closed);
        Assert.Equal(pdf, await admin.GetByteArrayAsync($"{DocumentsUrl}/{document.Id}/content"));
        // Nothing of the closed record is copied to the new one.
        Assert.Empty(await factory.DocumentsOfAsync(second.Candidate.Id));
    }

    [Theory]
    [InlineData(CandidateStatus.ContractSigned, HttpStatusCode.BadRequest)]
    [InlineData(CandidateStatus.ReadyForActivation, HttpStatusCode.BadRequest)]
    [InlineData(CandidateStatus.Active, HttpStatusCode.Conflict)]
    [InlineData(CandidateStatus.Closed, HttpStatusCode.Conflict)]
    [Trait("AC", "AC-46.14")]
    public async Task A_reason_alone_does_not_close_a_signed_active_or_closed_candidate_and_none_is_corrected(CandidateStatus status, HttpStatusCode closing)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);
        var rows = (await factory.AuditLogsAsync(id)).Count;
        var candidate = await factory.CandidateAsync(id);

        using var close = await CloseAsync(admin, id);
        using var correct = await CorrectAsync(admin, id, new { fullName = "New Name", email = candidate.Email, positionTitle = "Cook" });

        Assert.Equal(closing, close.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, correct.StatusCode);
        Assert.Equal(status, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(rows, (await factory.AuditLogsAsync(id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-46.6")]
    public async Task A_closed_candidate_leaves_the_onboarding_count_and_stays_in_the_closed_filter()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);
        var before = (await DashboardKit.OverviewAsync(admin)).Workforce.Onboarding;

        using (var close = await CloseAsync(admin, id))
        {
            Assert.Equal(HttpStatusCode.OK, close.StatusCode);
        }

        Assert.Equal(before - 1, (await DashboardKit.OverviewAsync(admin)).Workforce.Onboarding);
        var listed = await admin.GetFromJsonAsync<List<CandidateSummary>>($"{CandidatesUrl}?status=Closed");
        Assert.Contains(listed!, candidate => candidate.Id == id);
    }
}
