using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailOutbox;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmailOutboxAdminKit;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The completion email: its attachments, its cap, its template and the admin's retry (AC-16.12).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionEmailTests(ApiFactory factory) : IAsyncLifetime
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    public Task InitializeAsync() => Task.CompletedTask;

    // Candidate jobs a test leaves pending would be sent by the next test's drain; clear them (and failed ones) here.
    public Task DisposeAsync() => factory.QueryAsync(db => db.EmailOutbox.Where(job => job.CandidateId != null).ExecuteDeleteAsync());

    private Task<EmailOutboxItem> JobOfAsync(Guid candidateId) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(job => job.CandidateId == candidateId));

    private async Task<List<byte[]>> GuidesInOrderAsync(string token)
    {
        using var client = factory.CreateClient();
        var guides = new List<byte[]>();
        foreach (var item in (await client.GetInductionAsync(token)).Items)
        {
            guides.Add(await client.GetByteArrayAsync(PdfUrl(token, item.VersionId)));
        }

        return guides;
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task The_completion_email_goes_to_the_candidate_with_the_agreement_the_acknowledgement_and_every_guide_in_title_order()
    {
        using var admin = await AdminAsync();
        var suffix = Guid.NewGuid().ToString("N");
        await MandatoryDocumentAsync(admin, $"Induction Z {suffix}");
        await MandatoryDocumentAsync(admin, $"Induction A {suffix}");
        var (id, token) = await factory.ContractSignedAsync(admin);
        // Read before signing: the induction is closed to the candidate once it is signed.
        var guides = await GuidesInOrderAsync(token);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var candidate = await factory.CandidateAsync(id);
        var mails = factory.EmailSender.Sent.Count;

        await factory.DrainOutboxAsync();

        var mail = Assert.Single(factory.EmailSender.Sent.Skip(mails), sent => sent.To == candidate.Email && sent.Subject == "Your onboarding is complete");
        Assert.Contains(candidate.FullName, mail.Body, StringComparison.Ordinal);
        Assert.Equal(EmailTemplateKit.DefaultCompany, mail.Identity);
        Assert.DoesNotContain(OnboardingCompleteSender.OmittedNotice, mail.Body, StringComparison.Ordinal);
        var attachments = mail.Attachments!;
        var signature = Assert.Single(await factory.SignaturesOfAsync(id));
        Assert.Equal(signature.SignedSha256, Sha256(attachments[0].Content.ToArray()));
        Assert.Equal((await factory.InductionRowAsync(id))!.PdfSha256, Sha256(attachments[1].Content.ToArray()));
        Assert.Equal(guides.Select(Sha256), attachments.Skip(2).Select(file => Sha256(file.Content.ToArray())));
        var job = await JobOfAsync(id);
        Assert.Equal((EmailOutboxStatus.Sent, 0), (job.Status, job.Attempts));
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task A_candidate_with_no_locked_versions_gets_the_agreement_and_the_acknowledgement_only()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        await factory.UnlockAllAsync(id);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var mails = factory.EmailSender.Sent.Count;

        await factory.DrainOutboxAsync();

        var mail = Assert.Single(factory.EmailSender.Sent.Skip(mails), sent => sent.To == factory.CandidateAsync(id).Result.Email);
        Assert.Equal(2, mail.Attachments!.Count);
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task Guides_past_the_size_cap_are_left_out_and_the_body_says_so_once()
    {
        using var admin = await AdminAsync();
        var suffix = Guid.NewGuid().ToString("N");
        var ids = new List<Guid>();
        try
        {
            for (var number = 1; number <= 4; number++)
            {
                var big = Pdf(9 * 1024 * 1024);
                ids.Add((await MandatoryDocumentAsync(admin, $"Big {number} {suffix}", pdf: big)).Id);
            }

            var (id, token) = await factory.ContractSignedAsync(admin);
            (await factory.SignInductionOkAsync(token, id)).Dispose();
            var mails = factory.EmailSender.Sent.Count;

            await factory.DrainOutboxAsync();

            var mail = Assert.Single(factory.EmailSender.Sent.Skip(mails), sent => sent.To == factory.CandidateAsync(id).Result.Email);
            Assert.Equal(1, mail.Body.Split(OnboardingCompleteSender.OmittedNotice).Length - 1);
            Assert.True(mail.Attachments!.Sum(file => (long)file.Content.Length) <= OnboardingCompleteSender.MaxAttachmentBytes);
            var attachedBig = mail.Attachments!.Count(file => file.Content.Length >= 9 * 1024 * 1024);
            Assert.Equal(3, attachedBig);
            Assert.Equal(CoreSuite.Modules.Hr.Candidates.CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(id)).Status);
        }
        finally
        {
            // The four big documents must not be locked to every later candidate of the shared database.
            foreach (var hsId in ids)
            {
                (await HsDocumentKit.SetActiveAsync(admin, hsId, false)).Dispose();
            }
        }
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task The_completion_email_uses_the_editable_template()
    {
        using var admin = await AdminAsync();
        try
        {
            await EmailTemplateKit.SaveOkAsync(admin, EmailTemplateKey.OnboardingComplete, "Welcome aboard", "All done. Files attached.");
            var (id, token) = await factory.ContractSignedAsync(admin);
            (await factory.SignInductionOkAsync(token, id)).Dispose();
            var mails = factory.EmailSender.Sent.Count;

            await factory.DrainOutboxAsync();

            var mail = Assert.Single(factory.EmailSender.Sent.Skip(mails), sent => sent.To == factory.CandidateAsync(id).Result.Email);
            Assert.Equal("Welcome aboard", mail.Subject);
            Assert.Contains("All done. Files attached.", mail.Body, StringComparison.Ordinal);
        }
        finally
        {
            (await EmailTemplateKit.ResetAsync(admin, EmailTemplateKey.OnboardingComplete)).Dispose();
        }
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task A_failed_send_is_counted_listed_for_the_admin_and_retried_there()
    {
        using var admin = await AdminAsync();
        var address = $"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@example.com";
        var (id, token) = await factory.ContractSignedAsync(admin, address);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var queued = await JobOfAsync(id);
        var now = DateTimeOffset.UtcNow;

        // One failed attempt each time it is due again: the fifth ends in Failed.
        for (var attempt = 1; attempt <= EmailOutboxItem.MaxAttempts; attempt++)
        {
            await factory.ProcessAsync(now.AddHours(attempt * 2));
        }

        var failed = await JobOfAsync(id);
        Assert.Equal((EmailOutboxStatus.Failed, EmailOutboxItem.MaxAttempts, nameof(EmailFailureReason.Unknown)), (failed.Status, failed.Attempts, failed.LastError));
        var listed = (await admin.GetFromJsonAsync<EmailOutboxPageResponse>($"{EmailOutboxAdminKit.Url}?status=Failed"))!.Items.Single(item => item.Id == queued.Id);
        Assert.Equal((null, id, (await factory.CandidateAsync(id)).FullName), (listed.EmployeeId, listed.CandidateId, listed.RecipientName));

        using var retry = await admin.PostAsync(RetryUrl(queued.Id), null);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var retried = (await retry.Content.ReadFromJsonAsync<EmailOutboxItemResponse>())!;
        Assert.Equal((EmailOutboxStatus.Pending, 0, id), (retried.Status, retried.Attempts, retried.CandidateId));
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task Retry_all_puts_a_failed_candidate_job_back_in_the_queue()
    {
        using var admin = await AdminAsync();
        var address = $"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@example.com";
        var (id, token) = await factory.ContractSignedAsync(admin, address);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var now = DateTimeOffset.UtcNow;
        for (var attempt = 1; attempt <= EmailOutboxItem.MaxAttempts; attempt++)
        {
            await factory.ProcessAsync(now.AddHours(attempt * 2));
        }

        using var response = await admin.PostAsync($"{EmailOutboxAdminKit.Url}/retry-failed", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await JobOfAsync(id);
        Assert.Equal((EmailOutboxStatus.Pending, 0), (job.Status, job.Attempts));
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task A_job_for_a_candidate_who_is_gone_from_the_finished_statuses_fails_with_a_fixed_code()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);
        // A job for a candidate who has not signed (not reachable through the API): the sender refuses it, never mails it.
        var jobId = await factory.QueryAsync(async db =>
        {
            var job = EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, id, DateTimeOffset.UtcNow);
            db.EmailOutbox.Add(job);
            await db.SaveChangesAsync();
            return job.Id;
        });
        var mails = factory.EmailSender.Sent.Count;
        try
        {
            await factory.DrainOutboxAsync();

            var job = await factory.JobAsync(jobId);
            Assert.Equal((EmailOutboxStatus.Pending, 1, OnboardingCompleteSender.NotEligibleCode), (job.Status, job.Attempts, job.LastError));
            Assert.DoesNotContain(factory.EmailSender.Sent.Skip(mails), sent => sent.To == factory.CandidateAsync(id).Result.Email);
        }
        finally
        {
            // Pending jobs of the shared database would be retried by every later drain: cancel through the state machine.
            await factory.QueryAsync(async db =>
            {
                var job = await db.EmailOutbox.SingleAsync(row => row.Id == jobId);
                job.Cancel(DateTimeOffset.UtcNow);
                return await db.SaveChangesAsync();
            });
        }
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task Sending_waits_while_another_transaction_holds_the_candidates_row()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var mails = factory.EmailSender.Sent.Count;

        // The sender share-locks the candidate: a conversion holding FOR UPDATE must finish before the email goes out.
        await factory.SendWhileCandidateLockedAsync(id, async () =>
        {
            await factory.DrainOutboxAsync();
            return true;
        });

        Assert.Single(factory.EmailSender.Sent.Skip(mails), sent => sent.To == factory.CandidateAsync(id).Result.Email);
    }
}
