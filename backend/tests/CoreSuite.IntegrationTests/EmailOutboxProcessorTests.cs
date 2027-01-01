using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.HsDocuments.EmailHsLink;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.OutboxKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The sender: issues a link, emails it, and records the outcome of every attempt.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailOutboxProcessorTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<(HttpClient Admin, EmployeeResponse Employee)> AssignedEmployeeAsync(bool undeliverable = false)
    {
        var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        var employee = undeliverable ? await factory.NewUndeliverableEmployeeAsync(admin) : await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        await factory.DrainOutboxAsync();
        return (admin, employee);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task A_due_job_issues_a_link_emails_it_and_is_marked_sent()
    {
        using var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);

        await factory.DrainOutboxAsync();

        var mail = Assert.Single(factory.SentTo(employee.Email));
        var token = TokenIn(mail.Body);
        Assert.Equal(43, token.Length);
        Assert.StartsWith($"{ApiFactory.SpaOrigin}/hs/", mail.Body[mail.Body.IndexOf(ApiFactory.SpaOrigin, StringComparison.Ordinal)..]);
        var link = (await factory.HsLinkOfAsync(employee.Id))!;
        Assert.Equal(LinkToken.Hash(token), link.TokenHash);
        Assert.InRange(link.ExpiresAt, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(7).AddMinutes(5));
        Assert.Contains(link.ExpiresAt.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), mail.Body, StringComparison.Ordinal);
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));
        Assert.Equal((EmailOutboxStatus.Sent, 0), (job.Status, job.Attempts));
        Assert.NotNull(job.SentAt);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Sending_a_new_link_replaces_the_previous_one()
    {
        var (admin, employee) = await AssignedEmployeeAsync();
        using var _ = admin;
        var oldHash = (await factory.HsLinkOfAsync(employee.Id))!.TokenHash;
        using var queued = await admin.PostAsync(EmailUrl(employee.Id), null);
        Assert.Equal(HttpStatusCode.Accepted, queued.StatusCode);

        await factory.DrainOutboxAsync();

        var mails = factory.SentTo(employee.Email).ToList();
        Assert.Equal(2, mails.Count);
        var current = (await factory.HsLinkOfAsync(employee.Id))!.TokenHash;
        Assert.NotEqual(oldHash, current);
        Assert.Equal(LinkToken.Hash(TokenIn(mails[1].Body)), current);
        Assert.NotEqual(oldHash, LinkToken.Hash(TokenIn(mails[1].Body)));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task A_failed_send_counts_the_attempt_backs_off_and_keeps_the_old_link()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var oldUrl = (await RegenerateOkAsync(admin, employee.Id)).Url;
        await SetEmailAsync(admin, employee.Id, $"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@example.com");
        using var queued = await admin.PostAsync(EmailUrl(employee.Id), null);
        var jobId = (await queued.Content.ReadFromJsonAsync<HsLinkEmailQueuedResponse>())!.JobId;
        var before = DateTimeOffset.UtcNow;

        await factory.DrainOutboxAsync();

        var job = await factory.JobAsync(jobId);
        Assert.Equal((EmailOutboxStatus.Pending, 1, nameof(EmailFailureReason.InvalidRecipient)), (job.Status, job.Attempts, job.LastError));
        Assert.InRange(job.NextAttemptAt, before.AddSeconds(55), DateTimeOffset.UtcNow.AddSeconds(65));
        // The failed send rolled back its new link: the copied link the admin holds still works.
        Assert.Equal(HashOfUrl(oldUrl), (await factory.HsLinkOfAsync(employee.Id))!.TokenHash);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task A_job_that_is_not_yet_due_is_skipped_until_its_time()
    {
        var (admin, employee) = await AssignedEmployeeAsync(undeliverable: true);
        using var _ = admin;
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));
        Assert.Equal(1, job.Attempts);
        var attempts = factory.EmailSender.Attempts;

        await factory.DrainOutboxAsync();

        Assert.Equal(attempts, factory.EmailSender.Attempts);
        await factory.DrainOutboxAsync(job.NextAttemptAt.AddSeconds(1));
        Assert.Equal(2, (await factory.JobAsync(job.Id)).Attempts);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task The_fifth_failed_attempt_ends_the_job_in_failed_and_sends_stop()
    {
        var (admin, employee) = await AssignedEmployeeAsync(undeliverable: true);
        using var _ = admin;
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));
        for (var attempt = 2; attempt <= EmailOutboxItem.MaxAttempts; attempt++)
        {
            var due = (await factory.JobAsync(job.Id)).NextAttemptAt;
            await factory.DrainOutboxAsync(due.AddSeconds(1));
        }

        var failed = await factory.JobAsync(job.Id);
        Assert.Equal((EmailOutboxStatus.Failed, 5, nameof(EmailFailureReason.InvalidRecipient)), (failed.Status, failed.Attempts, failed.LastError));
        var attempts = factory.EmailSender.Attempts;
        await factory.DrainOutboxAsync(DateTimeOffset.UtcNow.AddDays(1));
        Assert.Equal(attempts, factory.EmailSender.Attempts);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task The_sent_check_constraint_refuses_a_sent_job_without_a_time()
    {
        var (admin, employee) = await AssignedEmployeeAsync();
        using var _ = admin;
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));

        var exception = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => factory.QueryAsync(async db =>
            await db.Database.ExecuteSqlAsync($"UPDATE hr.email_outbox SET status = 'Sent', sent_at = NULL WHERE id = {job.Id}")));

        Assert.Equal("ck_email_outbox_sent_has_time", exception.ConstraintName);
    }
}
