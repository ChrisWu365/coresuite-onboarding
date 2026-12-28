using System.Net;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.SignedCloseKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The locks of closing after signing (AC-46.32, AC-49.5). <c>FOR KEY SHARE</c> is held where the request updates the row without
/// changing a key, so only the handler's own lock can make it wait.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class CandidateSignedCloseLockTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-49.1")]
    public async Task Closing_waits_for_the_candidate_row()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.candidates WHERE id = {id} FOR KEY SHARE"),
            () => CloseWithAsync(admin, id, Withdrawal()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-49.1")]
    public async Task Closing_waits_for_an_induction_signing_in_progress_and_then_refuses_that_condition()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);

        var documentId = Assert.Single(await factory.SignaturesOfAsync(id)).SignedDocumentId;

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                var candidate = (await db.Candidates.FromSql($"SELECT * FROM hr.candidates WHERE id = {id} FOR UPDATE").ToListAsync()).Single();
                candidate.CompleteInduction();
                db.HsInductions.Add(HsInduction.Create(
                    id, documentId, DateTimeOffset.UtcNow, "127.0.0.1", "test", SignatureMethod.Typed, "Test", new string('a', 64)));
                await db.SaveChangesAsync();
            },
            () => CloseWithAsync(admin, id, new { outcome = "ConditionNotMet", condition = "HsInduction" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-49.1")]
    public async Task Activating_waits_for_a_closing_in_progress_and_is_then_refused()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);

        using var response = await factory.SendWhileRowIsLockedAsync(
            id, candidate => candidate.CloseSigned(new SignedClosing(ClosingOutcome.EnteredInError, Note: "Twice."), null, true, NzToday()),
            () => admin.PostAsync($"{CandidatesApiTests.CandidatesUrl}/{id}/activate", null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Null((await factory.CandidateAsync(id)).ConvertedEmployeeId);
    }

    [Fact]
    [Trait("AC", "AC-46.3")]
    public async Task Closing_after_signing_waits_for_the_row_lock_of_the_agreement()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contracts WHERE candidate_id = {id} FOR KEY SHARE"),
            () => CloseWithAsync(admin, id, Withdrawal()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-49.5")]
    public async Task Closing_waits_for_a_sender_that_holds_the_job_and_leaves_a_sent_email_as_it_is()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                var jobs = await db.EmailOutbox.FromSql($"SELECT * FROM hr.email_outbox WHERE candidate_id = {id} FOR UPDATE").ToListAsync();
                jobs.Single().MarkSent(DateTimeOffset.UtcNow);
                await db.SaveChangesAsync();
            },
            () => CloseWithAsync(admin, id, Withdrawal()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EmailOutboxStatus.Sent, Assert.Single(await factory.CandidateJobsAsync(id)).Status);
    }

    // The job appears after the first job lock found nothing, and its sender holds it while waiting for the candidate: the second
    // look must skip it (waiting would deadlock) and the sender then cancels it.
    [Fact]
    [Trait("AC", "AC-49.5")]
    public async Task A_job_queued_while_closing_waits_and_held_by_the_sender_does_not_deadlock()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);
        await using var signing = factory.Services.CreateAsyncScope();
        var signingDb = signing.TenantDb();
        await using var signingTransaction = await signingDb.Database.BeginTransactionAsync();
        // NO KEY UPDATE: the closing's FOR UPDATE waits for it, while the job below can still take its foreign key share lock.
        await signingDb.Database.ExecuteSqlAsync($"SELECT id FROM hr.candidates WHERE id = {id} FOR NO KEY UPDATE");

        var closing = CloseWithAsync(admin, id, Withdrawal());
        await BlockedRequest.WaitAsync(closing, TimeSpan.FromSeconds(2));
        Assert.False(closing.IsCompleted);

        // Queued and claimed before the closing gets the candidate, as the induction and then the sender would.
        var job = EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, id, DateTimeOffset.UtcNow);
        await using (var queuing = factory.Services.CreateAsyncScope())
        {
            var db = queuing.TenantDb();
            db.EmailOutbox.Add(job);
            await db.SaveChangesAsync();
        }

        await using var sender = factory.Services.CreateAsyncScope();
        var senderDb = sender.TenantDb();
        await using var senderTransaction = await senderDb.Database.BeginTransactionAsync();
        await senderDb.Database.ExecuteSqlAsync($"SELECT id FROM hr.email_outbox WHERE id = {job.Id} FOR UPDATE");

        await signingTransaction.CommitAsync();
        using var response = await closing.WaitAsync(TimeSpan.FromSeconds(10));
        await senderTransaction.CommitAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // The held job was skipped, not waited for; the sender then finds the candidate closed and cancels it.
        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobAsync(job.Id)).Status);
        await factory.DrainOutboxAsync();
        Assert.Equal(EmailOutboxStatus.Cancelled, (await factory.JobAsync(job.Id)).Status);
    }

    // A job queued in that window that nobody holds is cancelled by the closing itself.
    [Fact]
    [Trait("AC", "AC-49.5")]
    public async Task A_job_queued_while_closing_waits_for_the_candidate_is_cancelled()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.candidates WHERE id = {id} FOR UPDATE");
                // Queued by the holder, committed only when it releases: the closing's first job lock cannot see it.
                db.EmailOutbox.Add(EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, id, DateTimeOffset.UtcNow));
                await db.SaveChangesAsync();
            },
            () => CloseWithAsync(admin, id, Withdrawal()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EmailOutboxStatus.Cancelled, Assert.Single(await factory.CandidateJobsAsync(id)).Status);
    }
}
