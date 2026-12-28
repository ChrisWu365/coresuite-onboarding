using System.Net;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SignedCloseKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What closing after signing does to the rest: the link, the email address, the queued email and the signed files (slice 49).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateSignedCloseEffectTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-49.1")]
    public async Task The_link_answers_closed_the_email_is_free_and_no_count_holds_the_candidate()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InductedAsync(admin);
        var email = (await factory.CandidateAsync(id)).Email;
        var before = (await DashboardKit.OverviewAsync(admin)).Workforce.Onboarding;

        await CloseOkAsync(admin, id, Withdrawal());

        Assert.Equal(before - 1, (await DashboardKit.OverviewAsync(admin)).Workforce.Onboarding);
        using var anonymous = factory.CreateClient();
        foreach (var url in new[] { $"{PortalUrl}/{token}", SigningKit.SignedUrl(token), AcknowledgementUrl(token) })
        {
            using var response = await anonymous.GetAsync(url);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("closed", await ForbiddenReasonAsync(response));
        }

        Assert.NotEqual(id, (await CreateAsync(admin, email)).Candidate.Id);
        using var activate = await admin.PostAsync($"{CandidatesUrl}/{id}/activate", null);
        Assert.Equal(HttpStatusCode.Conflict, activate.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC-49.5")]
    public async Task The_unsent_or_failed_completion_email_is_cancelled_and_never_sent(bool failed)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        if (failed)
        {
            await factory.QueryAsync(async db =>
            {
                var job = await db.EmailOutbox.SingleAsync(row => row.CandidateId == id);
                for (var attempt = 0; attempt < EmailOutboxItem.MaxAttempts; attempt++)
                {
                    job.AttemptFailed("TestFailure", DateTimeOffset.UtcNow);
                }

                return await db.SaveChangesAsync();
            });
        }

        var history = (await factory.AuditLogsAsync(id)).Count;
        var email = (await factory.CandidateAsync(id)).Email;

        await CloseOkAsync(admin, id, Withdrawal());

        Assert.Equal(EmailOutboxStatus.Cancelled, Assert.Single(await factory.CandidateJobsAsync(id)).Status);
        Assert.Equal(history + 1, (await factory.AuditLogsAsync(id)).Count);
        var mails = factory.EmailSender.Sent.Count;
        await factory.DrainOutboxAsync();
        Assert.DoesNotContain(factory.EmailSender.Sent.Skip(mails), sent => sent.To == email);
    }

    [Fact]
    [Trait("AC", "AC-49.5")]
    public async Task The_sender_cancels_a_job_whose_candidate_is_closed_instead_of_counting_an_attempt()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);
        await CloseOkAsync(admin, id, Withdrawal());
        // A job the closing did not see (not reachable through the API).
        await factory.QueryAsync(db =>
        {
            db.EmailOutbox.Add(EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, id, DateTimeOffset.UtcNow));
            return db.SaveChangesAsync();
        });

        await factory.DrainOutboxAsync();

        var job = Assert.Single(await factory.CandidateJobsAsync(id));
        Assert.Equal((EmailOutboxStatus.Cancelled, 0, null), (job.Status, job.Attempts, job.LastError));
    }

    [Fact]
    [Trait("AC", "AC-46.12")]
    public async Task The_signed_hs_acknowledgement_stays_downloadable_after_closing()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        var sha256 = await factory.QueryAsync(db => db.HsInductions.Where(row => row.CandidateId == id).Select(row => row.PdfSha256).SingleAsync());

        await CloseOkAsync(admin, id, Withdrawal());

        using var response = await admin.GetAsync($"{CandidatesUrl}/{id}/hs-acknowledgement");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(sha256, SigningKit.Sha256(await response.Content.ReadAsByteArrayAsync()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC-49.9")]
    public async Task HR_cannot_replace_the_signed_agreement_by_an_upload(bool closed)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        if (closed)
        {
            await CloseOkAsync(admin, id, Withdrawal());
        }

        var signature = Assert.Single(await factory.SignaturesOfAsync(id));
        var files = factory.StoredFiles().Count;

        using var upload = await ReviewTestKit.PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.SignedContracts);

        Assert.Equal(HttpStatusCode.Conflict, upload.StatusCode);
        Assert.Equal(files, factory.StoredFiles().Count);
        var stored = await admin.GetByteArrayAsync($"{DocumentsUrl}/{signature.SignedDocumentId}/content");
        Assert.Equal(signature.SignedSha256, SigningKit.Sha256(stored));
    }

    [Fact]
    [Trait("AC", "AC-49.9")]
    public async Task No_upload_changes_the_signed_agreement_after_the_activation()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        var signature = Assert.Single(await factory.SignaturesOfAsync(id));
        using var activated = await admin.PostAsync($"{CandidatesUrl}/{id}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        var employeeId = (await factory.CandidateAsync(id)).ConvertedEmployeeId!.Value;

        using var onCandidate = await ReviewTestKit.PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.SignedContracts);
        using var onEmployee = await EmployeeUploadKit.PostEmployeeUploadAsync(admin, employeeId, Pdf(), DocumentTypeIds.SignedContracts);

        Assert.Equal(HttpStatusCode.Conflict, onCandidate.StatusCode);
        // The employee route never accepts this type (and only ever adds documents).
        Assert.Equal(HttpStatusCode.BadRequest, onEmployee.StatusCode);
        var stored = await admin.GetByteArrayAsync($"{DocumentsUrl}/{signature.SignedDocumentId}/content");
        Assert.Equal(signature.SignedSha256, SigningKit.Sha256(stored));
    }
}
