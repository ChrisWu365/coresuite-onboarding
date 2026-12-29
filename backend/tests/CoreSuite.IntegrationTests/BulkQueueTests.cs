using System.Net;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Who takes turns for the link queue, what a check does not lock, and other companies' people.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class BulkQueueTests(ApiFactory factory)
{
    private static string QueueKey(BulkCompany company) => $"{company.Tenant}:hs-link-queue";

    [Fact]
    [Trait("AC", "AC-53.11")]
    public async Task Document_requests_with_the_same_people_take_turns_for_the_emails()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var first = await CreateHsOkAsync(company.Admin, "First");
        var second = await CreateHsOkAsync(company.Admin, "Second");
        var ids = await factory.PeopleAsync(new Person("A"), new Person("B"));
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey(company));
        var one = company.Admin.BulkOkAsync(DocumentsUrl, DocumentsBody([ids[0], ids[1]], [first.Id], false));
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 1, one);
        var two = company.Admin.BulkOkAsync(DocumentsUrl, DocumentsBody([ids[1], ids[0]], [second.Id], false));
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 2, two);
        await held.ReleaseAsync();

        Assert.Equal((2, 2), ((await one).DoneCount, (await one).EmailCount));
        Assert.Equal((2, 0), ((await two).DoneCount, (await two).EmailCount));
    }

    [Fact]
    [Trait("AC", "AC-53.11")]
    public async Task A_single_link_email_waits_its_turn_too()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var ids = await factory.PeopleAsync(new Person("Single"));
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey(company));
        var send = company.Admin.PostAsync(OutboxKit.EmailUrl(ids[0]), null);
        await held.WaitForAdvisoryWaitersAsync(QueueKey(company), 1, send);
        await held.ReleaseAsync();

        using var response = await send;
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-53.7")]
    public async Task A_check_takes_no_lock()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var document = await CreateHsOkAsync(company.Admin);
        var site = await company.Admin.NewSiteAsync();
        var ids = await factory.PeopleAsync(new Person("Free"));
        await using var held = await HeldLocks.TakeAsync(factory.OwnerConnectionString, $"tenant_id = '{company.Tenant}'", ["employees", "sites", "hs_documents"]);
        await using var queue = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, QueueKey(company));

        BulkResult[] checks =
        [
            await company.Admin.BulkOkAsync(SiteUrl, SiteBody(ids, site.Id, true)).WaitAsync(TimeSpan.FromSeconds(10)),
            await company.Admin.BulkOkAsync(DocumentsUrl, DocumentsBody(ids, [document.Id], true)).WaitAsync(TimeSpan.FromSeconds(10)),
            await company.Admin.BulkOkAsync(LinksUrl, LinksBody(ids, true)).WaitAsync(TimeSpan.FromSeconds(10)),
        ];

        Assert.All(checks, check => Assert.Equal(1, check.DoneCount));
    }

    [Theory]
    [InlineData(DocumentsUrl)]
    [InlineData(LinksUrl)]
    [Trait("AC", "AC-53.10")]
    public async Task People_of_another_company_are_not_found_and_nothing_of_theirs_changes(string url)
    {
        using var other = await factory.CompanyAsync();
        Guid[] foreign;
        using (other.Enter())
        {
            foreign = await factory.PeopleAsync(new Person("Other Company"));
        }

        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var document = await CreateHsOkAsync(company.Admin);
        var body = url == LinksUrl ? LinksBody(foreign, false) : DocumentsBody(foreign, [document.Id], false);

        var result = await company.Admin.BulkOkAsync(url, body);

        var person = Assert.Single(result.People);
        Assert.Equal((BulkOutcome.NotFound, null), (person.Outcome, person.FullName));
        using var otherScope = other.Enter();
        Assert.Empty(await factory.JobsOfAsync(foreign[0]));
        Assert.Empty(await factory.HsAssignedAuditAsync(foreign[0]));
    }

    [Fact]
    [Trait("AC", "AC-53.9")]
    public async Task The_action_applies_the_rules_again_when_something_changed_after_the_check()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var site = await company.Admin.NewSiteAsync();
        var ids = await factory.PeopleAsync(new Person("Taken Meanwhile"));
        var check = await company.Admin.BulkOkAsync(SiteUrl, SiteBody(ids, site.Id, true));
        await EmployeeSiteKit.AssignOkAsync(company.Admin, ids[0], site.Id);

        var done = await company.Admin.BulkOkAsync(SiteUrl, SiteBody(ids, site.Id, false));

        Assert.Equal((1, 0), (check.DoneCount, done.DoneCount));
        Assert.Equal(BulkOutcome.AlreadyAssigned, Assert.Single(done.People).Outcome);
    }
}
