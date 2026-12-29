using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Each lock of the bulk actions, seen from a second connection that holds a mode only that lock conflicts with.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance), Trait("AC", "AC-53.11")]
public class BulkLockTests(ApiFactory factory)
{
    private static string QueueKey(BulkCompany company) => $"{company.Tenant}:hs-link-queue";

    private async Task AssertWaitsAsync(string sql, Func<Task<HttpResponseMessage>> send)
    {
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, sql);
        var request = send();
        await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
        Assert.False(request.IsCompleted, "The request finished without waiting for the held lock.");
        await held.ReleaseAsync();
        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-53.15")]
    public async Task A_site_assignment_waits_for_the_employee()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var site = await company.Admin.NewSiteAsync();
        var ids = await factory.PeopleAsync(new Person("Locked"));

        // FOR SHARE conflicts with the handler's FOR NO KEY UPDATE and not with the key share of the insert's foreign key.
        await AssertWaitsAsync(
            $"SELECT id FROM hr.employees WHERE id = '{ids[0]}' FOR SHARE",
            () => company.Admin.PostAsJsonAsync(SiteUrl, SiteBody(ids, site.Id, false)));
    }

    [Fact]
    [Trait("AC", "AC-53.15")]
    public async Task A_site_assignment_waits_for_a_change_of_the_site()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var site = await company.Admin.NewSiteAsync();
        var ids = await factory.PeopleAsync(new Person("Waits"));

        await AssertWaitsAsync(
            $"SELECT id FROM hr.sites WHERE id = '{site.Id}' FOR NO KEY UPDATE",
            () => company.Admin.PostAsJsonAsync(SiteUrl, SiteBody(ids, site.Id, false)));
    }

    [Fact]
    public async Task A_document_assignment_waits_for_the_document()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var document = await CreateHsOkAsync(company.Admin);
        var ids = await factory.PeopleAsync(new Person("Waits"));

        await AssertWaitsAsync(
            $"SELECT id FROM hr.hs_documents WHERE id = '{document.Id}' FOR NO KEY UPDATE",
            () => company.Admin.PostAsJsonAsync(DocumentsUrl, DocumentsBody(ids, [document.Id], false)));
    }

    [Fact]
    public async Task Overlapping_link_requests_take_turns_and_email_nobody_twice()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var ids = await factory.PeopleAsync(new Person("A"), new Person("B"), new Person("C"));
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey(company));
        var first = company.Admin.BulkOkAsync(LinksUrl, LinksBody([ids[0], ids[1], ids[2]], false));
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 1, first);
        var second = company.Admin.BulkOkAsync(LinksUrl, LinksBody([ids[2], ids[1]], false));
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 2, second);
        await held.ReleaseAsync();

        Assert.Equal(3, (await first).DoneCount);
        Assert.Equal([BulkOutcome.EmailWaiting, BulkOutcome.EmailWaiting], (await second).People.Select(person => person.Outcome));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retrying_failed_emails_and_bulk_links_take_turns(bool all)
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var ids = await factory.PeopleAsync(new Person("A"), new Person("B"));
        var jobs = new List<Guid>();
        foreach (var id in ids)
        {
            jobs.Add(await factory.AddJobAsync(id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow.AddHours(-1)));
        }

        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey(company));
        var retry = company.Admin.PostAsync(all ? "/api/admin/email-outbox/retry-failed" : $"/api/admin/email-outbox/{jobs[1]}/retry", null);
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 1, retry);
        var bulk = company.Admin.BulkOkAsync(LinksUrl, LinksBody([ids[1], ids[0]], false));
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 2, bulk);
        await held.ReleaseAsync();

        using var retried = await retry;
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal(all ? 0 : 1, (await bulk).DoneCount);
    }

    [Fact]
    public async Task A_link_copied_during_a_bulk_run_is_not_replaced()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var ids = await factory.PeopleAsync(new Person("Copied"));
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey(company));
        var copy = company.Admin.PostAsync(OutboxKit.LinkUrl(ids[0]), null);
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 1, copy);
        var bulk = company.Admin.BulkOkAsync(LinksUrl, LinksBody(ids, false));
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 2, bulk);
        await held.ReleaseAsync();

        using var copied = await copy;
        Assert.Equal(HttpStatusCode.OK, copied.StatusCode);
        Assert.Equal(BulkOutcome.LinkRecent, Assert.Single((await bulk).People).Outcome);
    }
}
