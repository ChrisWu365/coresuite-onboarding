using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class BulkHsTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-53.16")]
    [Trait("AC", "AC-53.17")]
    public async Task Several_documents_give_each_person_what_they_lack_and_one_email()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var first = await CreateHsOkAsync(company.Admin, "First");
        var second = await CreateHsOkAsync(company.Admin, "Second");
        var ids = await factory.PeopleAsync(
            new Person("A New"), new Person("B Half"), new Person("C All"), new Person("D Leaving", LifecycleStatus.OffboardingInProgress));
        await AssignHsOkAsync(company.Admin, first.Id, ids[1], ids[2]);
        await AssignHsOkAsync(company.Admin, second.Id, ids[2]);
        // B's earlier email is sent, C's is still waiting.
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"DELETE FROM hr.email_outbox WHERE employee_id = {ids[1]}"));
        Guid[] documents = [second.Id, first.Id, second.Id];

        var check = await company.Admin.BulkOkAsync(DocumentsUrl, DocumentsBody(ids, documents, true));

        Assert.Empty(await factory.JobsOfAsync(ids[0]));
        Assert.Empty(await factory.AcksOfAsync(second.Id, ids[1]));
        Assert.Equal(
            [(ids[0], BulkOutcome.Done), (ids[1], BulkOutcome.Done), (ids[2], BulkOutcome.AlreadyAssigned), (ids[3], BulkOutcome.NotEligible)],
            check.Outcomes());
        Assert.Equal((2, 2), (check.DoneCount, check.EmailCount));

        var done = await company.Admin.BulkOkAsync(DocumentsUrl, DocumentsBody(ids, documents, false));

        Assert.Equal(check.Outcomes(), done.Outcomes());
        Assert.Equal((2, 2), (done.DoneCount, done.EmailCount));
        Assert.Single(await factory.JobsOfAsync(ids[0]));
        Assert.Single(await factory.AcksOfAsync(second.Id, ids[1]));
        var history = await factory.HsAssignedAuditAsync(ids[0]);
        Assert.Equal(
            new[] { $"{first.Id} v1", $"{second.Id} v1" }.Order(), history.Select(log => log.Reason).Order());

        var again = await company.Admin.BulkOkAsync(DocumentsUrl, DocumentsBody(ids, documents, false));

        Assert.Equal((0, 0), (again.DoneCount, again.EmailCount));
    }

    [Theory]
    [InlineData(false, HttpStatusCode.NotFound)]
    [InlineData(true, HttpStatusCode.Conflict)]
    [Trait("AC", "AC-53.16")]
    public async Task An_unknown_or_deactivated_document_saves_nobody(bool deactivated, HttpStatusCode expected)
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var good = await CreateHsOkAsync(company.Admin);
        var bad = Guid.NewGuid();
        if (deactivated)
        {
            bad = (await CreateHsOkAsync(company.Admin, "Off")).Id;
            (await SetActiveAsync(company.Admin, bad, false)).Dispose();
        }

        var ids = await factory.PeopleAsync(new Person("Nobody Saved"));

        using var response = await company.Admin.PostAsJsonAsync(DocumentsUrl, DocumentsBody(ids, [good.Id, bad], false));

        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(await factory.AcksOfDocumentAsync(good.Id));
    }

    [Fact]
    [Trait("AC", "AC-53.18")]
    public async Task Links_go_to_who_has_no_waiting_email_and_no_link_of_today()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var ids = await factory.PeopleAsync(
            new Person("A Fresh"), new Person("B Waiting"), new Person("C Copied"), new Person("D Left", LifecycleStatus.Inactive), new Person("E Yesterday"));
        (await company.Admin.PostAsync(OutboxKit.EmailUrl(ids[1]), null)).Dispose();
        await OutboxKit.RegenerateOkAsync(company.Admin, ids[2]);
        await OutboxKit.RegenerateOkAsync(company.Admin, ids[4]);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.hs_links SET created_at = now() - interval '25 hours' WHERE employee_id = {ids[4]}"));

        var check = await company.Admin.BulkOkAsync(LinksUrl, LinksBody(ids, true));

        Assert.Empty(await factory.JobsOfAsync(ids[0]));
        Assert.Equal(
            [(ids[0], BulkOutcome.Done), (ids[1], BulkOutcome.EmailWaiting), (ids[2], BulkOutcome.LinkRecent),
                (ids[3], BulkOutcome.NotEligible), (ids[4], BulkOutcome.Done)],
            check.Outcomes());
        Assert.Equal((2, 2), (check.DoneCount, check.EmailCount));

        var done = await company.Admin.BulkOkAsync(LinksUrl, LinksBody(ids, false));

        Assert.Equal(check.Outcomes(), done.Outcomes());
        var job = Assert.Single(await factory.JobsOfAsync(ids[0]));
        Assert.Equal((EmailOutboxKind.HsLink, EmailOutboxStatus.Pending), (job.Kind, job.Status));
        var log = Assert.Single(await factory.EmployeeAuditAsync(ids[0]), row => row.Action == EmployeeAuditActions.HsLinkEmailQueued);
        Assert.Equal((AuditLog.EmployeeEntity, job.Id.ToString()), (log.EntityType, log.Reason));

        var again = await company.Admin.BulkOkAsync(LinksUrl, LinksBody(ids, false));

        Assert.Equal(0, again.DoneCount);
        Assert.Single(await factory.JobsOfAsync(ids[0]));
    }
}
