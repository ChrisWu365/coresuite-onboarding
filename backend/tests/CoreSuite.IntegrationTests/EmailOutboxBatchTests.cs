using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.OutboxKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The sender sends up to 100 due jobs in one batch request and stores a new link only for an accepted email.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailOutboxBatchTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>An eligible employee with a working link the admin holds, and a due job.</summary>
    private async Task<(EmployeeResponse Employee, string OldHash, Guid JobId)> EmployeeWithLinkAndJobAsync(HttpClient admin, bool undeliverable = false)
    {
        var employee = undeliverable ? await factory.NewUndeliverableEmployeeAsync(admin) : await factory.NewLegacyEmployeeAsync(admin);
        var oldHash = HashOfUrl((await RegenerateOkAsync(admin, employee.Id)).Url);
        var jobId = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow.AddMinutes(-1));
        return (employee, oldHash, jobId);
    }

    private async Task<string> HashOfAsync(Guid employeeId) => (await factory.HsLinkOfAsync(employeeId))!.TokenHash;

    [Fact]
    [Trait("AC", "AC-07.7")]
    public async Task AC_07_7_Due_jobs_go_out_in_one_batch_request_each_to_its_own_employee_with_its_own_fresh_link()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var people = new List<(EmployeeResponse Employee, string OldHash, Guid JobId)>();
        for (var i = 0; i < 3; i++)
        {
            people.Add(await EmployeeWithLinkAndJobAsync(admin));
        }

        var requests = factory.EmailSender.BatchRequests;
        Assert.Equal(3, await factory.ProcessAsync());

        Assert.Equal(requests + 1, factory.EmailSender.BatchRequests);
        var tokens = new HashSet<string>();
        foreach (var (employee, oldHash, jobId) in people)
        {
            var mail = Assert.Single(factory.SentTo(employee.Email));
            Assert.Contains(employee.FullName, mail.Body, StringComparison.Ordinal);
            var token = TokenIn(mail.Body);
            Assert.True(tokens.Add(token));
            Assert.Equal(LinkToken.Hash(token), await HashOfAsync(employee.Id));
            Assert.NotEqual(oldHash, await HashOfAsync(employee.Id));
            Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(jobId)).Status);
        }
    }

    [Fact]
    [Trait("AC", "AC-07.7")]
    public async Task AC_07_7_More_than_100_due_jobs_take_two_requests()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var jobIds = new List<Guid>();
        for (var i = 0; i < 101; i++)
        {
            var employee = await factory.NewLegacyEmployeeAsync(admin);
            jobIds.Add(await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        var requests = factory.EmailSender.BatchRequests;
        Assert.Equal(101, await factory.ProcessAsync());

        Assert.Equal(requests + 2, factory.EmailSender.BatchRequests);
        foreach (var jobId in jobIds)
        {
            Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(jobId)).Status);
        }
    }

    [Fact]
    [Trait("AC", "AC-07.8")]
    public async Task AC_07_8_A_rejected_email_fails_its_job_alone_and_its_previous_link_keeps_working()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var accepted = await EmployeeWithLinkAndJobAsync(admin);
        var rejected = await EmployeeWithLinkAndJobAsync(admin, undeliverable: true);
        var before = DateTimeOffset.UtcNow;

        var requests = factory.EmailSender.BatchRequests;
        await factory.ProcessAsync();

        Assert.Equal(requests + 1, factory.EmailSender.BatchRequests);
        var sent = await factory.JobAsync(accepted.JobId);
        Assert.Equal((EmailOutboxStatus.Sent, 0), (sent.Status, sent.Attempts));
        Assert.NotEqual(accepted.OldHash, await HashOfAsync(accepted.Employee.Id));
        var failed = await factory.JobAsync(rejected.JobId);
        Assert.Equal((EmailOutboxStatus.Pending, 1, nameof(EmailFailureReason.InvalidRecipient)), (failed.Status, failed.Attempts, failed.LastError));
        Assert.InRange(failed.NextAttemptAt, before.AddSeconds(55), DateTimeOffset.UtcNow.AddSeconds(65));
        Assert.Equal(rejected.OldHash, await HashOfAsync(rejected.Employee.Id));
        Assert.Empty(factory.SentTo(rejected.Employee.Email));
    }

    [Fact]
    [Trait("AC", "AC-07.9")]
    public async Task AC_07_9_A_failed_request_fails_every_job_stores_no_link_and_skips_ineligible_and_cancelled_jobs()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        // The leaving employee is made first: creating an activated worker sends whatever is queued, which must not be the jobs below.
        var leaving = await factory.NewInactiveEmployeeAsync(admin);
        var first = await EmployeeWithLinkAndJobAsync(admin);
        var second = await EmployeeWithLinkAndJobAsync(admin);
        var ineligibleJob = await factory.AddJobAsync(leaving.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow.AddMinutes(-1));
        var cancelled = await factory.NewLegacyEmployeeAsync(admin);
        var cancelledJob = await factory.AddJobAsync(cancelled.Id, EmailOutboxStatus.Cancelled, DateTimeOffset.UtcNow.AddMinutes(-1));
        factory.EmailSender.BeforeSendBatch = () => throw new HttpRequestException("The provider answered 503.");
        try
        {
            await factory.ProcessAsync();
        }
        finally
        {
            factory.EmailSender.BeforeSendBatch = null;
        }

        foreach (var person in new[] { first, second })
        {
            var job = await factory.JobAsync(person.JobId);
            Assert.Equal((EmailOutboxStatus.Pending, 1, nameof(EmailFailureReason.Unavailable)), (job.Status, job.Attempts, job.LastError));
            Assert.Equal(person.OldHash, await HashOfAsync(person.Employee.Id));
            Assert.Empty(factory.SentTo(person.Employee.Email));
        }

        var ineligible = await factory.JobAsync(ineligibleJob);
        Assert.Equal((EmailOutboxStatus.Pending, 1, EmailOutboxProcessor.NotEligibleCode), (ineligible.Status, ineligible.Attempts, ineligible.LastError));
        Assert.Null(await factory.HsLinkOfAsync(leaving.Id));
        Assert.Equal((EmailOutboxStatus.Cancelled, EmailOutboxItem.MaxAttempts), ((await factory.JobAsync(cancelledJob)).Status, (await factory.JobAsync(cancelledJob)).Attempts));
        Assert.Empty(factory.SentTo(cancelled.Email));
    }

    [Fact]
    [Trait("AC", "AC-07.9")]
    public async Task AC_07_9_A_sender_that_returns_the_wrong_number_of_results_fails_every_job_and_stores_no_link()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var first = await EmployeeWithLinkAndJobAsync(admin);
        var second = await EmployeeWithLinkAndJobAsync(admin);
        factory.EmailSender.ShapeBatchResults = results => [.. results.Take(1)];
        try
        {
            await factory.ProcessAsync();
        }
        finally
        {
            factory.EmailSender.ShapeBatchResults = null;
        }

        foreach (var person in new[] { first, second })
        {
            var job = await factory.JobAsync(person.JobId);
            Assert.Equal((EmailOutboxStatus.Pending, 1, nameof(EmailFailureReason.Unknown)), (job.Status, job.Attempts, job.LastError));
            Assert.Equal(person.OldHash, await HashOfAsync(person.Employee.Id));
        }
    }
}
