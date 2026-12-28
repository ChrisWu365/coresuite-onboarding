using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.HsDocuments.EmailHsLink;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.OutboxKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The admin regenerates an employee's H&amp;S link, or queues it for email.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsLinkEndpointTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.11")]
    [Trait("AC", "AC-45.21")]
    public async Task Regenerating_returns_the_link_stores_only_its_hash_and_replaces_the_old_link()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        var first = await RegenerateOkAsync(admin, employee.Id);
        var second = await RegenerateOkAsync(admin, employee.Id);

        Assert.StartsWith($"{ApiFactory.SpaOrigin}/hs/", second.Url, StringComparison.Ordinal);
        Assert.NotEqual(first.Url, second.Url);
        Assert.InRange(second.ExpiresAt, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(7).AddMinutes(5));
        var row = (await factory.HsLinkOfAsync(employee.Id))!;
        Assert.Equal(HashOfUrl(second.Url), row.TokenHash);
        Assert.Equal(64, row.TokenHash.Length);
        Assert.DoesNotContain(second.Url[(second.Url.LastIndexOf('/') + 1)..], row.TokenHash, StringComparison.Ordinal);
        Assert.Empty(await factory.JobsOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Regenerating_is_audited_without_personal_data_or_the_link()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        var link = await RegenerateOkAsync(admin, employee.Id);

        var audit = Assert.Single(await factory.EmployeeAuditAsync(employee.Id), log => log.Action == EmployeeAuditActions.HsLinkRegenerated);
        Assert.Equal(AuditLog.EmployeeEntity, audit.EntityType);
        Assert.Null(audit.Reason);
        Assert.DoesNotContain(link.Url[(link.Url.LastIndexOf('/') + 1)..], audit.Actor, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Queuing_the_email_answers_202_with_the_job_id_and_a_second_request_returns_the_same_job()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        using var first = await admin.PostAsync(EmailUrl(employee.Id), null);
        using var second = await admin.PostAsync(EmailUrl(employee.Id), null);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        var jobId = (await first.Content.ReadFromJsonAsync<HsLinkEmailQueuedResponse>())!.JobId;
        Assert.Equal(jobId, (await second.Content.ReadFromJsonAsync<HsLinkEmailQueuedResponse>())!.JobId);
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));
        Assert.Equal((jobId, EmailOutboxKind.HsLink, EmailOutboxStatus.Pending), (job.Id, job.Kind, job.Status));
        var audits = (await factory.EmployeeAuditAsync(employee.Id)).Where(log => log.Action == EmployeeAuditActions.HsLinkEmailQueued).ToList();
        Assert.Equal(2, audits.Count);
        Assert.All(audits, audit => Assert.Equal(jobId.ToString(), audit.Reason));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Queuing_after_the_earlier_email_was_sent_creates_a_new_job()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        using var first = await admin.PostAsync(EmailUrl(employee.Id), null);
        await factory.DrainOutboxAsync();

        using var second = await admin.PostAsync(EmailUrl(employee.Id), null);

        Assert.NotEqual(
            (await first.Content.ReadFromJsonAsync<HsLinkEmailQueuedResponse>())!.JobId,
            (await second.Content.ReadFromJsonAsync<HsLinkEmailQueuedResponse>())!.JobId);
        Assert.Equal(2, (await factory.JobsOfAsync(employee.Id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task An_unknown_employee_gets_404_and_nothing_is_written()
    {
        using var admin = await AdminAsync();
        var unknown = Guid.NewGuid();

        using var link = await admin.PostAsync(LinkUrl(unknown), null);
        using var email = await admin.PostAsync(EmailUrl(unknown), null);

        Assert.Equal(HttpStatusCode.NotFound, link.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, email.StatusCode);
        Assert.Null(await factory.HsLinkOfAsync(unknown));
        Assert.Empty(await factory.JobsOfAsync(unknown));
    }

    [Fact]
    [Trait("AC", "AC-05.16")]
    public async Task Unauthenticated_requests_get_401_and_non_admins_403()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        foreach (var (client, expected) in new[] { (anonymous, HttpStatusCode.Unauthorized), (staff, HttpStatusCode.Forbidden) })
        {
            using var link = await client.PostAsync(LinkUrl(employee.Id), null);
            using var email = await client.PostAsync(EmailUrl(employee.Id), null);
            Assert.Equal(expected, link.StatusCode);
            Assert.Equal(expected, email.StatusCode);
        }

        Assert.Null(await factory.HsLinkOfAsync(employee.Id));
        Assert.Empty(await factory.JobsOfAsync(employee.Id));
    }
}
