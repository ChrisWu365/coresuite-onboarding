using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.EmailOutboxAdminKit;
using static CoreSuite.IntegrationTests.OutboxKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Copying a new H&amp;S link cancels the employee's waiting and failed link emails.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-05.23")]
public class EmailOutboxCancelTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Copying_a_link_cancels_pending_and_failed_jobs_with_one_audit_row_each_and_issues_the_link()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        var failed = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, now.AddMinutes(-2));
        var pending = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, now.AddMinutes(-1));

        var link = await RegenerateOkAsync(admin, employee.Id);

        Assert.Equal(EmailOutboxStatus.Cancelled, (await factory.JobAsync(failed)).Status);
        Assert.Equal(EmailOutboxStatus.Cancelled, (await factory.JobAsync(pending)).Status);
        var cancelled = await factory.CancelAuditAsync(employee.Id);
        Assert.Equal(new[] { failed.ToString(), pending.ToString() }.Order(StringComparer.Ordinal), cancelled.Select(log => log.Reason!).Order(StringComparer.Ordinal));
        Assert.All(cancelled, log => Assert.Equal(AuditLog.EmployeeEntity, log.EntityType));
        Assert.All(cancelled, log => Assert.False(string.IsNullOrEmpty(log.Actor)));
        Assert.Equal(HashOfUrl(link.Url), (await factory.HsLinkOfAsync(employee.Id))!.TokenHash);
        Assert.Single(await factory.EmployeeAuditAsync(employee.Id), log => log.Action == EmployeeAuditActions.HsLinkRegenerated);
        // The sender has nothing left to send: the copied link stays the working one.
        await factory.DrainOutboxAsync();
        Assert.Empty(factory.SentTo(employee.Email));
        Assert.Equal(HashOfUrl(link.Url), (await factory.HsLinkOfAsync(employee.Id))!.TokenHash);
    }

    [Fact]
    public async Task Copying_a_link_leaves_sent_jobs_and_other_employees_jobs_alone()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var other = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        var sent = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Sent, now.AddMinutes(-3));
        var otherFailed = await factory.AddJobAsync(other.Id, EmailOutboxStatus.Failed, now.AddMinutes(-2));
        var otherPending = await factory.AddJobAsync(other.Id, EmailOutboxStatus.Pending, now.AddMinutes(-1));

        await RegenerateOkAsync(admin, employee.Id);

        Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(sent)).Status);
        Assert.Equal(EmailOutboxStatus.Failed, (await factory.JobAsync(otherFailed)).Status);
        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobAsync(otherPending)).Status);
        Assert.Empty(await factory.CancelAuditAsync(employee.Id));
        Assert.Empty(await factory.CancelAuditAsync(other.Id));
    }

    [Fact]
    public async Task Copying_a_link_without_jobs_writes_no_cancel_audit()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        await RegenerateOkAsync(admin, employee.Id);

        Assert.Empty(await factory.CancelAuditAsync(employee.Id));
        Assert.Single(await factory.EmployeeAuditAsync(employee.Id), log => log.Action == EmployeeAuditActions.HsLinkRegenerated);
    }

    [Fact]
    public async Task A_refused_copy_cancels_nothing()
    {
        using var admin = await AdminAsync();
        var job = await factory.AddJobAsync((await factory.NewLegacyEmployeeAsync(admin)).Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow);
        using var unknown = await admin.PostAsync(LinkUrl(Guid.NewGuid()), null);
        using var staff = await factory.CreateStaffClientAsync();
        var employeeId = (await factory.JobAsync(job)).EmployeeId!.Value;

        using var forbidden = await staff.PostAsync(LinkUrl(employeeId), null);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobAsync(job)).Status);
        Assert.Empty(await factory.CancelAuditAsync(employeeId));

        // An employee who is no longer eligible: the copy is refused with 409 and the waiting job is left as it was.
        var inactive = await factory.NewInactiveEmployeeAsync(admin);
        var inactiveJob = await factory.AddJobAsync(inactive.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow);

        using var notEligible = await admin.PostAsync(LinkUrl(inactive.Id), null);

        Assert.Equal(HttpStatusCode.Conflict, notEligible.StatusCode);
        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobAsync(inactiveJob)).Status);
        Assert.Empty(await factory.CancelAuditAsync(inactive.Id));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    public async Task Retrying_a_cancelled_job_is_a_409_and_it_stays_cancelled()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var id = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Cancelled, DateTimeOffset.UtcNow);

        using var response = await admin.PostAsync(RetryUrl(id), null);

        await AssertConflictAsync(response, "This is not possible while the status of the email is");
        Assert.Equal(EmailOutboxStatus.Cancelled, (await factory.JobAsync(id)).Status);
        Assert.Empty(await factory.RetryAuditAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.22")]
    public async Task Retry_all_leaves_cancelled_jobs_alone_and_does_not_count_them()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        var cancelled = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Cancelled, now.AddMinutes(-1));
        var failed = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, now.AddMinutes(-2));

        var result = await RetryFailedOkAsync(admin);

        Assert.Equal((1, 0), (result.RetriedCount, result.SkippedCount));
        Assert.Equal(EmailOutboxStatus.Cancelled, (await factory.JobAsync(cancelled)).Status);
        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobAsync(failed)).Status);
        Assert.Equal(failed.ToString(), Assert.Single(await factory.RetryAuditAsync(employee.Id)).Reason);
    }

    [Fact]
    [Trait("AC", "AC-05.21")]
    public async Task The_status_filter_accepts_cancelled_and_returns_only_those()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Sent, now.AddMinutes(-3));
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, now.AddMinutes(-2));
        var cancelled = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Cancelled, now.AddMinutes(-1));

        var page = await ListOkAsync(admin, "?status=Cancelled");

        var item = Assert.Single(page.Items);
        Assert.Equal((cancelled, EmailOutboxStatus.Cancelled), (item.Id, item.Status));
        Assert.Equal(1, page.TotalCount);
    }
}
