using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.InductionKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A bulk activation ends as a single one, and counts the emails it queues (AC-62.9, 62.18).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class BulkActivationStateTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => factory.EmptyEmailOutboxAsync();

    [Fact]
    [Trait("AC", "AC-62.9")]
    [Trait("AC", "AC-62.18")]
    public async Task A_bulk_activation_ends_as_a_single_one_and_queues_the_emails_it_counted()
    {
        var site = await factory.NewSiteCompanyForActivationAsync();
        using var company = site;
        using var working = company.Enter();
        var admin = company.Admin;
        await MandatoryDocumentAsync(admin, "Before the invite");
        var emails = new[] { "former-one@example.com", "former-two@example.com" };
        await factory.PeopleAsync(
            new Person("Former One", LifecycleStatus.Inactive, Email: emails[0]), new Person("Former Two", LifecycleStatus.Inactive, Email: emails[1]));
        var ids = new List<Guid>();
        foreach (var email in emails)
        {
            var (id, token) = await factory.ContractSignedAsync(admin, email);
            (await factory.SignInductionOkAsync(token, id)).Dispose();
            ids.Add(id);
        }

        await MandatoryDocumentAsync(admin, "After the invite");

        var check = await admin.CheckAsync([.. ids]);
        await ActivationKit.ActivateOkAsync(admin, ids[0]);
        var done = await admin.ActivateAllAsync(ids[1]);

        Assert.Equal((2, 2), (check.DoneCount, check.EmailCount));
        Assert.Equal((1, 1), (done.DoneCount, done.EmailCount));
        var single = await SnapshotAsync(ids[0]);
        var bulk = await SnapshotAsync(ids[1]);
        Assert.Equal(single, bulk);
        // Two equal but empty parts would prove nothing.
        foreach (var kind in new[] { "document ", "contract ", "ack ", "audit " })
        {
            Assert.Contains($"\n{kind}", bulk);
        }

        Assert.Contains("job HsLink Pending", bulk);
        Assert.Contains("continues a former employment: True", bulk);

        var again = await admin.ActivateAllAsync([.. ids]);

        Assert.Equal([ActivationOutcome.AlreadyActivated, ActivationOutcome.AlreadyActivated], again.Outcomes());
        Assert.Equal(0, again.EmailCount);
        Assert.Equal(bulk, await SnapshotAsync(ids[1]));
    }

    [Fact]
    [Trait("AC", "AC-62.18")]
    public async Task Nothing_is_queued_for_a_person_who_completed_every_mandatory_document()
    {
        using var company = await factory.NewSiteCompanyForActivationAsync();
        using var working = company.Enter();
        await MandatoryDocumentAsync(company.Admin, "Only one");
        var (id, _) = await factory.InductedAsync(company.Admin);

        var check = await company.Admin.CheckAsync(id);
        var done = await company.Admin.ActivateAllAsync(id);

        Assert.Equal((1, 0, 1, 0), (check.DoneCount, check.EmailCount, done.DoneCount, done.EmailCount));
    }

    /// <summary>Everything an activation leaves behind, without the ids and names that differ between two people.</summary>
    private Task<string> SnapshotAsync(Guid candidateId) => factory.QueryAsync(async db =>
    {
        var candidate = await db.Candidates.AsNoTracking().SingleAsync(row => row.Id == candidateId);
        var employee = await db.Employees.AsNoTracking().SingleAsync(row => row.CandidateId == candidateId);
        var lines = new List<string>
        {
            $"candidate {candidate.Status} converted {candidate.ConvertedEmployeeId == employee.Id}",
            $"employee {employee.LifecycleStatus} {employee.PositionTitle} {employee.StartDate} {employee.TaxCode} {employee.WorkRightsStatus}",
            $"continues a former employment: {employee.PreviousEmployeeId is not null}",
        };
        lines.AddRange(await db.Documents.AsNoTracking().Where(row => row.CandidateId == candidateId)
            .OrderBy(row => row.DocumentTypeId)
            .Select(row => $"document {row.DocumentTypeId} moved {row.EmployeeId == employee.Id}").ToListAsync());
        var contracts = await db.Contracts.AsNoTracking().Where(row => row.CandidateId == candidateId).ToListAsync();
        lines.AddRange(contracts.Select(row => $"contract {row.Status} moved {row.EmployeeId == employee.Id}"));
        lines.AddRange((await db.HsAcknowledgements.AsNoTracking().Where(row => row.EmployeeId == employee.Id)
            .OrderBy(row => row.HsDocumentId).ToListAsync())
            .Select(row => $"ack {row.HsDocumentId} v{row.DocumentVersion} {row.Status} {row.AcknowledgedAt is not null}"));
        var subjects = contracts.Select(row => row.Id).Append(employee.Id).Append(candidateId).ToArray();
        var logs = await db.AuditLogs.AsNoTracking()
            .Where(row => subjects.Contains(row.EntityId) && row.Action != CandidateAuditActions.Created)
            .OrderBy(row => row.OccurredAt).ToListAsync();
        var from = logs.SkipWhile(row => row.Action != ContractAuditActions.AssignedToEmployee);
        lines.AddRange(from.Select(row => $"audit {row.EntityType} {row.Action} {row.FromStatus} {row.ToStatus} {row.Actor == AuditLog.CandidateActor}"));
        lines.AddRange(await db.EmailOutbox.AsNoTracking().Where(row => row.EmployeeId == employee.Id && row.Kind == EmailOutboxKind.HsLink)
            .Select(row => $"job {row.Kind} {row.Status}").ToListAsync());
        return string.Join('\n', lines);
    });
}
