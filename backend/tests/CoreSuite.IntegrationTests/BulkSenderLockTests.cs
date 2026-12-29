using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.HsDocuments.RegenerateHsLink;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The sender against the requests that lock the same rows. A run that loses a deadlock only logs it, so each test also asks
/// for what the run should have sent.
/// </summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding), Trait("AC", "AC-53.11")]
public class BulkSenderLockTests(ApiFactory factory)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    private static string QueueKey => $"{DefaultTenant.Id}:hs-link-queue";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<Guid> LinkJobAsync(Guid employeeId) =>
        factory.AddJobAsync(employeeId, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow.AddHours(-1));

    private Task<EmailOutboxItem> CompletionJobAsync(Guid candidateId) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(job => job.CandidateId == candidateId));

    private static async Task StillRunningAsync(Task task)
    {
        await BlockedRequest.WaitAsync(task, Wait);
        Assert.False(task.IsCompleted, "The step finished without waiting for what the test holds.");
    }

    private async Task DeactivateAsync(HttpClient admin, Guid document)
    {
        (await SetActiveAsync(admin, document, false)).Dispose();
        await factory.DrainOutboxAsync();
    }

    [Fact]
    public async Task The_sender_holds_no_link_job_while_it_waits_for_a_candidate()
    {
        using var admin = await AdminAsync();
        using var other = await AdminAsync();
        await factory.DrainOutboxAsync();
        var (candidate, _) = await factory.InductedAsync(admin);
        var document = (await CreateHsOkAsync(admin, "Cycle A")).Id;
        var employee = (await factory.PeopleAsync(new Person("Cycle A")))[0];
        await LinkJobAsync(employee);
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey);
        var copy = other.PostAsync(OutboxKit.LinkUrl(employee), null);
        await StillRunningAsync(copy);
        var activation = ActivationKit.PostActivateAsync(admin, candidate);
        await StillRunningAsync(activation);
        var sender = factory.ProcessAsync();
        await StillRunningAsync(sender);
        await held.ReleaseAsync();

        using var copied = await copy.WaitAsync(Limit);
        using var activated = await activation.WaitAsync(Limit);
        await sender.WaitAsync(Limit);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (copied.StatusCode, activated.StatusCode));
        Assert.Equal(EmailOutboxStatus.Sent, (await CompletionJobAsync(candidate)).Status);
        await DeactivateAsync(admin, document);
    }

    [Fact]
    public async Task The_sender_holds_no_link_job_while_it_waits_for_an_employee()
    {
        using var admin = await AdminAsync();
        using var other = await AdminAsync();
        await factory.DrainOutboxAsync();
        var site = (await admin.NewSiteAsync()).Id;
        var ids = (await factory.PeopleAsync(new Person("Cycle B one"), new Person("Cycle B two"))).Order().ToArray();
        var first = await LinkJobAsync(ids[0]);
        await LinkJobAsync(ids[1]);
        await using var held = await HeldLocks.TakeSqlAsync(
            factory.OwnerConnectionString, $"SELECT id FROM hr.employees WHERE id = '{ids[1]}' FOR SHARE");
        var bulk = admin.PostAsJsonAsync(SiteUrl, SiteBody(ids, site, false));
        await StillRunningAsync(bulk);
        var sender = factory.ProcessAsync();
        await StillRunningAsync(sender);
        var copy = other.PostAsync(OutboxKit.LinkUrl(ids[1]), null);
        // May finish here: the sender holds no job of this person while it waits. Were it to hold one, the copy would wait for it.
        await BlockedRequest.WaitAsync(copy, Wait);
        await held.ReleaseAsync();

        using var assigned = await bulk.WaitAsync(Limit);
        using var copied = await copy.WaitAsync(Limit);
        await sender.WaitAsync(Limit);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (assigned.StatusCode, copied.StatusCode));
        Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(first)).Status);
    }

    [Fact]
    public async Task Retrying_a_candidate_email_holds_no_queue_lock_while_it_waits_for_the_job()
    {
        using var admin = await AdminAsync();
        using var retrier = await AdminAsync();
        using var closer = await AdminAsync();
        var (candidate, _) = await factory.InductedAsync(admin);
        var document = (await CreateHsOkAsync(admin, "Cycle C")).Id;
        var job = await factory.QueryAsync(async db =>
        {
            var row = await db.EmailOutbox.SingleAsync(item => item.CandidateId == candidate);
            for (var attempt = 0; attempt < EmailOutboxItem.MaxAttempts; attempt++)
            {
                row.AttemptFailed("ResendException", DateTimeOffset.UtcNow);
            }

            await db.SaveChangesAsync();
            return row.Id;
        });
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey);
        var retry = retrier.PostAsync($"/api/admin/email-outbox/{job}/retry", null);
        // May finish here: a candidate job needs no queue lock. Were the retry to ask for it, it would be queued for it first.
        await BlockedRequest.WaitAsync(retry, Wait);
        var activation = ActivationKit.PostActivateAsync(admin, candidate);
        await StillRunningAsync(activation);
        var close = CorrectionKit.CloseAsync(closer, candidate);
        await StillRunningAsync(close);
        await held.ReleaseAsync();

        using var retried = await retry.WaitAsync(Limit);
        using var activated = await activation.WaitAsync(Limit);
        using var closed = await close.WaitAsync(Limit);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (retried.StatusCode, activated.StatusCode));
        Assert.NotEqual(HttpStatusCode.InternalServerError, closed.StatusCode);
        await DeactivateAsync(admin, document);
    }

    [Fact]
    public async Task A_bulk_run_for_other_people_finishes_while_a_send_and_a_waiting_copy_are_in_progress()
    {
        using var admin = await AdminAsync();
        using var other = await AdminAsync();
        await factory.DrainOutboxAsync();
        var sent = (await factory.PeopleAsync(new Person("Being Sent")))[0];
        var others = await factory.PeopleAsync(new Person("Someone Else"));
        await LinkJobAsync(sent);
        var gate = new TaskCompletionSource();
        factory.EmailSender.BeforeSendBatch = () => gate.Task;
        try
        {
            var sender = factory.ProcessAsync();
            await StillRunningAsync(sender);
            var copy = other.PostAsync(OutboxKit.LinkUrl(sent), null);
            await StillRunningAsync(copy);

            var bulk = await admin.BulkOkAsync(LinksUrl, LinksBody(others, false)).WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(1, bulk.DoneCount);
            Assert.False(copy.IsCompleted);
            gate.SetResult();
            using var copied = await copy.WaitAsync(Limit);
            Assert.Equal(HttpStatusCode.OK, copied.StatusCode);
            await sender.WaitAsync(Limit);
        }
        finally
        {
            gate.TrySetResult();
            factory.EmailSender.BeforeSendBatch = null;
        }

        await factory.DrainOutboxAsync();
    }

    [Fact]
    public async Task A_link_copied_while_the_persons_email_is_being_sent_stays_the_valid_one()
    {
        using var admin = await AdminAsync();
        await factory.DrainOutboxAsync();
        var employee = (await factory.PeopleAsync(new Person("Copied Mid Send")))[0];
        var gate = new TaskCompletionSource();
        factory.EmailSender.BeforeSendBatch = () => gate.Task;
        try
        {
            await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey);
            var copy = admin.PostAsync(OutboxKit.LinkUrl(employee), null);
            await held.WaitForAdvisoryWaitersAsync(QueueKey, 1, copy);
            // Queued after the copy read the person's jobs, and claimed by the sender before the copy goes on.
            var job = await LinkJobAsync(employee);
            var sender = factory.ProcessAsync();
            await StillRunningAsync(sender);
            await held.ReleaseAsync();
            using var copied = await copy.WaitAsync(Limit);
            gate.SetResult();
            await sender.WaitAsync(Limit);

            Assert.Equal(HttpStatusCode.OK, copied.StatusCode);
            var url = (await copied.Content.ReadFromJsonAsync<HsLinkResponse>())!.Url;
            Assert.Equal(OutboxKit.HashOfUrl(url), (await factory.HsLinkOfAsync(employee))!.TokenHash);
            Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(job)).Status);
        }
        finally
        {
            gate.TrySetResult();
            factory.EmailSender.BeforeSendBatch = null;
        }
    }
}
