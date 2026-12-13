using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.HsDocuments.AssignHsDocument;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Assigning and retargeting queue one link email job per employee, in the caller's transaction.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailOutboxQueueTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Assigning_queues_one_pending_link_job_per_new_employee()
    {
        using var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        var first = await factory.NewLegacyEmployeeAsync(admin);
        var second = await factory.NewLegacyEmployeeAsync(admin);
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var result = await AssignHsOkAsync(admin, document.Id, first.Id, second.Id);

        Assert.Equal(2, result.EmailsQueued);
        foreach (var employee in new[] { first, second })
        {
            var job = Assert.Single(await factory.JobsOfAsync(employee.Id));
            Assert.Equal((EmailOutboxKind.HsLink, EmailOutboxStatus.Pending, 0), (job.Kind, job.Status, job.Attempts));
            Assert.InRange(job.NextAttemptAt, before, DateTimeOffset.UtcNow.AddSeconds(5));
            Assert.Null(job.LastError);
            Assert.Null(job.SentAt);
        }
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Assigning_twice_before_sending_leaves_one_pending_job()
    {
        using var admin = await AdminAsync();
        var first = await CreateHsOkAsync(admin, "Fire safety");
        var second = await CreateHsOkAsync(admin, "Manual handling");
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        var one = await AssignHsOkAsync(admin, first.Id, employee.Id);
        var two = await AssignHsOkAsync(admin, second.Id, employee.Id);
        var again = await AssignHsOkAsync(admin, second.Id, employee.Id);

        Assert.Equal((1, 0, 0), (one.EmailsQueued, two.EmailsQueued, again.EmailsQueued));
        Assert.Equal(1, two.AssignedCount);
        Assert.Single(await factory.JobsOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Assigning_to_everyone_queues_a_job_for_each_new_employee_only()
    {
        using var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        var early = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document.Id, early.Id);

        var fresh = await factory.NewLegacyEmployeeAsync(admin);

        using var response = await AssignHsAsync(admin, document.Id, new { all = true });
        var result = (await response.Content.ReadFromJsonAsync<AssignHsDocumentResponse>())!;

        // The shared database holds other tests' employees, some with a job waiting: the count is a bound, not an exact figure.
        Assert.InRange(result.EmailsQueued, 1, result.AssignedCount);
        Assert.Single(await factory.JobsOfAsync(fresh.Id));
        Assert.Single(await factory.JobsOfAsync(early.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Publishing_a_version_queues_a_job_only_for_a_holder_who_has_none_waiting()
    {
        using var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        var waiting = await factory.NewLegacyEmployeeAsync(admin);
        var sentAlready = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document.Id, waiting.Id, sentAlready.Id);
        await factory.DrainOutboxAsync();
        // Only "waiting" gets a fresh pending job (another document's assignment); "sentAlready" has none waiting.
        var other = await CreateHsOkAsync(admin, "Manual handling");
        await AssignHsOkAsync(admin, other.Id, waiting.Id);
        Assert.Contains(await factory.JobsOfAsync(waiting.Id), job => job.Status == EmailOutboxStatus.Pending);

        await PublishOkAsync(admin, document.Id);

        Assert.Equal(1, (await factory.JobsOfAsync(waiting.Id)).Count(job => job.Status == EmailOutboxStatus.Pending));
        var jobs = await factory.JobsOfAsync(sentAlready.Id);
        Assert.Equal(2, jobs.Count);
        Assert.Equal([EmailOutboxStatus.Sent, EmailOutboxStatus.Pending], jobs.Select(job => job.Status));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task A_refused_assignment_queues_nothing()
    {
        using var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        using (await SetActiveAsync(admin, document.Id, false))
        {
        }

        using var refused = await AssignHsAsync(admin, document.Id, new { employeeIds = new[] { employee.Id } });

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Empty(await factory.JobsOfAsync(employee.Id));
    }
}
