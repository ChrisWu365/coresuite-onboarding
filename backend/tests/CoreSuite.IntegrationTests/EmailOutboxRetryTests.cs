using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.EmailOutbox;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.EmailOutboxAdminKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Retrying one failed email, and retrying all of them.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-05.21")]
public class EmailOutboxRetryTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Retrying_a_failed_job_makes_it_pending_and_due_now_audits_it_and_the_sender_then_sends_it()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var id = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow.AddHours(-1));

        using var response = await admin.PostAsync(RetryUrl(id), null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<EmailOutboxItemResponse>())!;
        Assert.Equal((id, EmailOutboxStatus.Pending, 0, employee.FullName), (item.Id, item.Status, item.Attempts, item.RecipientName));
        Assert.InRange(item.NextAttemptAt, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddSeconds(5));
        var audit = Assert.Single(await factory.RetryAuditAsync(employee.Id));
        Assert.Equal(id.ToString(), audit.Reason);
        Assert.False(string.IsNullOrEmpty(audit.Actor));
        await factory.DrainOutboxAsync();
        Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(id)).Status);
        Assert.Single(factory.SentTo(employee.Email));
    }

    [Theory]
    [InlineData(EmailOutboxStatus.Pending)]
    [InlineData(EmailOutboxStatus.Sent)]
    public async Task Retrying_a_job_that_is_not_failed_is_a_409_and_changes_nothing(EmailOutboxStatus status)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var id = await factory.AddJobAsync(employee.Id, status, DateTimeOffset.UtcNow);

        using var response = await admin.PostAsync(RetryUrl(id), null);

        await AssertConflictAsync(response, "This is not possible while the status of the email is");
        Assert.Equal(status, (await factory.JobAsync(id)).Status);
        Assert.Empty(await factory.RetryAuditAsync(employee.Id));
    }

    [Fact]
    public async Task Retrying_while_the_employee_has_a_pending_job_is_a_409_and_the_job_stays_failed()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var failed = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow.AddMinutes(-5));
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow);

        using var response = await admin.PostAsync(RetryUrl(failed), null);

        await AssertConflictAsync(response, "already waiting to be sent");
        Assert.Equal((EmailOutboxStatus.Failed, 5), ((await factory.JobAsync(failed)).Status, (await factory.JobAsync(failed)).Attempts));
        Assert.Empty(await factory.RetryAuditAsync(employee.Id));
    }

    [Fact]
    public async Task Retrying_an_unknown_job_is_a_404()
    {
        using var admin = await AdminAsync();

        using var response = await admin.PostAsync(RetryUrl(Guid.NewGuid()), null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.22")]
    public async Task Retry_all_retries_the_newest_failure_of_each_employee_without_a_pending_job_and_skips_the_rest()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var twice = await factory.NewLegacyEmployeeAsync(admin);
        var blocked = await factory.NewLegacyEmployeeAsync(admin);
        var single = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        var older = await factory.AddJobAsync(twice.Id, EmailOutboxStatus.Failed, now.AddMinutes(-30));
        var newer = await factory.AddJobAsync(twice.Id, EmailOutboxStatus.Failed, now.AddMinutes(-20));
        var withSibling = await factory.AddJobAsync(blocked.Id, EmailOutboxStatus.Failed, now.AddMinutes(-10));
        await factory.AddJobAsync(blocked.Id, EmailOutboxStatus.Pending, now.AddMinutes(-5));
        var alone = await factory.AddJobAsync(single.Id, EmailOutboxStatus.Failed, now.AddMinutes(-1));

        var result = await RetryFailedOkAsync(admin);

        Assert.Equal((2, 2), (result.RetriedCount, result.SkippedCount));
        Assert.Equal(
            [EmailOutboxStatus.Failed, EmailOutboxStatus.Pending, EmailOutboxStatus.Failed, EmailOutboxStatus.Pending],
            [(await factory.JobAsync(older)).Status, (await factory.JobAsync(newer)).Status, (await factory.JobAsync(withSibling)).Status, (await factory.JobAsync(alone)).Status]);
        Assert.Equal(0, (await factory.JobAsync(newer)).Attempts);
        Assert.Equal(newer.ToString(), Assert.Single(await factory.RetryAuditAsync(twice.Id)).Reason);
        Assert.Empty(await factory.RetryAuditAsync(blocked.Id));
        Assert.Equal(alone.ToString(), Assert.Single(await factory.RetryAuditAsync(single.Id)).Reason);
        var again = await RetryFailedOkAsync(admin);
        Assert.Equal((0, 2), (again.RetriedCount, again.SkippedCount));
    }

    [Fact]
    [Trait("AC", "AC-05.22")]
    public async Task Retry_all_with_nothing_failed_returns_zero_counts()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();

        var result = await RetryFailedOkAsync(admin);

        Assert.Equal((0, 0), (result.RetriedCount, result.SkippedCount));
    }

    [Fact]
    [Trait("AC", "AC-05.22")]
    public async Task The_retry_endpoints_return_401_without_a_session_and_403_for_non_admins_and_change_nothing()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var id = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        foreach (var (client, expected) in new[] { (anonymous, HttpStatusCode.Unauthorized), (staff, HttpStatusCode.Forbidden) })
        {
            using var one = await client.PostAsync(RetryUrl(id), null);
            using var all = await client.PostAsync($"{Url}/retry-failed", null);
            Assert.Equal(expected, one.StatusCode);
            Assert.Equal(expected, all.StatusCode);
        }

        Assert.Equal(EmailOutboxStatus.Failed, (await factory.JobAsync(id)).Status);
        Assert.Empty(await factory.RetryAuditAsync(employee.Id));
    }
}
