using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.InductionKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the activation does with H&amp;S: the onboarding results become Acknowledged rows, what is newer becomes Pending.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateActivationHsTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<List<HsAcknowledgement>> AcksOfEmployeeAsync(Guid employeeId) =>
        factory.QueryAsync(db => db.HsAcknowledgements.AsNoTracking().Where(row => row.EmployeeId == employeeId).ToListAsync());

    [Fact]
    [Trait("AC", "AC-17.4")]
    public async Task Every_version_the_candidate_completed_becomes_an_acknowledged_row_at_its_completion_time_by_no_user()
    {
        using var admin = await AdminAsync();
        var document = await MandatoryDocumentAsync(admin, NewTitle());
        var (id, _) = await factory.InductedAsync(admin);
        var completed = (await factory.LockedRowsAsync(id)).Where(row => row.IsCompleted).ToList();
        Assert.NotEmpty(completed);
        var versions = await factory.QueryAsync(db => db.HsDocumentVersions.AsNoTracking().ToListAsync());

        var employee = await ActivateOkAsync(admin, id);

        var acknowledgements = await AcksOfEmployeeAsync(employee.Id);
        foreach (var row in completed)
        {
            var version = versions.Single(candidate => candidate.Id == row.HsDocumentVersionId);
            var ack = Assert.Single(acknowledgements, ack => ack.HsDocumentId == version.HsDocumentId && ack.DocumentVersion == version.Version);
            Assert.Equal(HsAcknowledgementStatus.Acknowledged, ack.Status);
            Assert.Equal(row.CompletedAt, ack.AcknowledgedAt);
            Assert.Null(ack.AcknowledgedByUserId);
        }

        Assert.Contains(acknowledgements, ack => ack.HsDocumentId == document.Id && ack.Status == HsAcknowledgementStatus.Acknowledged);
        // Nothing is left to ask: no Pending row, no link email, so the employee H&S link flow never asks again.
        Assert.DoesNotContain(acknowledgements, ack => ack.Status == HsAcknowledgementStatus.Pending && ack.HsDocumentId == document.Id);
        var audit = await factory.EmployeeAuditAllAsync(employee.Id);
        Assert.Equal(completed.Count, audit.Count(log => log.Action == EmployeeAuditActions.HsAcknowledged && log.Actor == AuditLog.CandidateActor));
    }

    [Fact]
    [Trait("AC", "AC-17.5")]
    public async Task A_newer_version_and_a_new_mandatory_document_become_pending_rows_with_one_link_email()
    {
        using var admin = await AdminAsync();
        var published = await MandatoryDocumentAsync(admin, NewTitle());
        var (id, _) = await factory.InductedAsync(admin);
        // After the invite: the document gets version 2, and another mandatory document appears. The candidate saw neither.
        var republished = await PublishOkAsync(admin, published.Id);
        var added = await MandatoryDocumentAsync(admin, NewTitle());
        // An optional document, and an inactive one, are not asked for.
        using var optional = await PostHsAsync(admin, PortalTestKit.Pdf(), NewTitle(), isMandatory: false, quiz: null);
        var inactive = await MandatoryDocumentAsync(admin, NewTitle());
        (await SetActiveAsync(admin, inactive.Id, false)).Dispose();

        var employee = await ActivateOkAsync(admin, id);

        var acknowledgements = await AcksOfEmployeeAsync(employee.Id);
        Assert.Equal(HsAcknowledgementStatus.Acknowledged, Assert.Single(acknowledgements, ack => ack.HsDocumentId == published.Id && ack.DocumentVersion == 1).Status);
        Assert.Equal(2, republished.CurrentVersion);
        Assert.Equal(HsAcknowledgementStatus.Pending, Assert.Single(acknowledgements, ack => ack.HsDocumentId == published.Id && ack.DocumentVersion == 2).Status);
        Assert.Equal(HsAcknowledgementStatus.Pending, Assert.Single(acknowledgements, ack => ack.HsDocumentId == added.Id).Status);
        Assert.DoesNotContain(acknowledgements, ack => ack.HsDocumentId == inactive.Id);
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));
        Assert.Equal((EmailOutboxKind.HsLink, EmailOutboxStatus.Pending), (job.Kind, job.Status));
        // Written in the same transaction as the employee, with its audit rows.
        Assert.Equal(
            acknowledgements.Count(ack => ack.Status == HsAcknowledgementStatus.Pending),
            (await factory.EmployeeAuditAllAsync(employee.Id)).Count(log => log.Action == EmployeeAuditActions.HsAssigned));
        await factory.DrainOutboxAsync();
    }
}
