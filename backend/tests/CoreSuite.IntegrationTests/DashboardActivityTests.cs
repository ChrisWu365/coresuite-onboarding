using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Activity;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.DashboardKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DashboardActivityTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.16")]
    [Trait("AC", "AC-23.9")]
    [Trait("AC", "AC-23.14")]
    public async Task At_most_five_rows_are_returned_newest_first_matching_the_audit_table_without_step_saves()
    {
        using var admin = await AdminAsync();
        // Enough rows that the limit applies whatever else the shared database holds.
        for (var i = 0; i < 3; i++)
        {
            await factory.NewActiveEmployeeAsync(admin);
        }

        var activity = await ActivityAsync(admin);

        Assert.Equal(5, RecentActivityHandler.Limit);
        Assert.Equal(RecentActivityHandler.Limit, activity.Count);
        Assert.DoesNotContain(activity, row => row.Action == CandidateAuditActions.StepSaved);
        var expected = await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.Action != CandidateAuditActions.StepSaved)
            .OrderByDescending(log => log.OccurredAt).ThenByDescending(log => log.Id).Take(RecentActivityHandler.Limit)
            .Select(log => new { log.EntityId, log.Action, log.Actor, log.EntityType }).ToListAsync());
        Assert.Equal(expected.Select(row => (row.EntityId, row.Action, row.Actor, row.EntityType)),
            activity.Select(row => (row.EntityId, row.Action, row.Actor, row.EntityType)));
        Assert.Equal(activity.OrderByDescending(row => row.OccurredAt).Select(row => row.OccurredAt), activity.Select(row => row.OccurredAt));
    }

    [Fact]
    [Trait("AC", "AC-06.16")]
    public async Task The_response_carries_no_reason_property_and_no_reason_text()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        // The candidate's activation row keeps the employee id in its free-text reason: the feed must not show it.
        var stored = (await factory.AuditLogsAsync(employee.CandidateId!.Value)).Last(log => log.Action == CandidateAuditActions.Activated);
        Assert.Equal(employee.Id.ToString(), stored.Reason);

        using var response = await admin.GetAsync(ActivityUrl);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains(employee.CandidateId!.Value.ToString(), body);
        Assert.DoesNotContain("reason", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fromStatus", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("toStatus", body, StringComparison.OrdinalIgnoreCase);
        var item = (await response.Content.ReadFromJsonAsync<List<ActivityItem>>())!.First(row => row.EntityId == employee.CandidateId);
        Assert.Equal(CandidateAuditActions.Activated, item.Action);
        Assert.Equal(AuditLog.CandidateEntity, item.EntityType);
        Assert.False(string.IsNullOrEmpty(item.Actor));
    }

    [Fact]
    [Trait("AC", "AC-06.16")]
    public async Task With_no_audit_rows_the_list_is_empty_and_fewer_than_five_are_all_returned()
    {
        var (empty, three) = await factory.InEmptyDatabaseAsync(
            async db =>
            {
                var none = await new RecentActivityHandler(db, FakeMember.All).HandleAsync(CancellationToken.None);
                db.AuditLogs.AddRange(Enumerable.Range(0, 3).Select(i =>
                    new AuditLog(AuditLog.EmployeeEntity, Guid.NewGuid(), "Probe", null, null, null, "actor", DateTimeOffset.UtcNow.AddMinutes(i))));
                await db.SaveChangesAsync();
                return (none, await new RecentActivityHandler(db, FakeMember.All).HandleAsync(CancellationToken.None));
            });

        Assert.Empty(empty);
        Assert.Equal(3, three.Count);
        Assert.Equal(three.OrderByDescending(row => row.OccurredAt).Select(row => row.OccurredAt), three.Select(row => row.OccurredAt));
    }

    [Fact]
    [Trait("AC", "AC-23.9")]
    [Trait("AC", "AC-23.14")]
    public async Task Rows_carry_the_name_of_the_candidate_employee_or_contracts_employee_and_a_step_save_never_shows()
    {
        var (items, candidateName, employeeName, contractId) = await factory.InEmptyDatabaseAsync(async db =>
        {
            var start = DateTimeOffset.UtcNow.AddHours(-1);
            var candidate = DashboardSeed.AddCandidate(db, "Priya Sharma", CandidateStatus.Invited, start);
            var employee = await DashboardSeed.AddActiveEmployeeAsync(db, "Sam Taylor");
            var document = Document.ForEmployee(employee.Id, DocumentTypeIds.EmploymentContracts, "c.pdf", "application/pdf", 1, $"key-{Guid.NewGuid():N}");
            db.Documents.Add(document);
            await db.SaveChangesAsync();
            var contract = Contract.Create(employee.Id, "Agreement", document.Id);
            db.Contracts.Add(contract);
            db.AuditLogs.AddRange(
                new AuditLog(AuditLog.CandidateEntity, candidate.Id, CandidateAuditActions.Submitted, null, null, "secret reason", "candidate", start.AddMinutes(1)),
                new AuditLog(AuditLog.EmployeeEntity, employee.Id, "Probe", null, null, null, "admin", start.AddMinutes(2)),
                new AuditLog(AuditLog.ContractEntity, contract.Id, "Probe", null, null, null, "admin", start.AddMinutes(3)),
                new AuditLog(AuditLog.HsDocumentEntity, Guid.NewGuid(), "Probe", null, null, null, "admin", start.AddMinutes(4)),
                new AuditLog(AuditLog.CandidateEntity, candidate.Id, CandidateAuditActions.StepSaved, null, null, "identity", "candidate", start.AddMinutes(5)));
            await db.SaveChangesAsync();
            return (await new RecentActivityHandler(db, FakeMember.All).HandleAsync(CancellationToken.None), candidate.FullName, employee.FullName, contract.Id);
        });

        Assert.DoesNotContain(items, row => row.Action == CandidateAuditActions.StepSaved);
        Assert.Equal(candidateName, items.Single(row => row.Action == CandidateAuditActions.Submitted).SubjectName);
        Assert.Equal(employeeName, items.Single(row => row.EntityType == AuditLog.EmployeeEntity && row.Action == "Probe").SubjectName);
        // A contract event is named after its employee; an entity with no resolvable subject has no name.
        Assert.Equal(employeeName, items.Single(row => row.EntityId == contractId).SubjectName);
        Assert.Null(items.Single(row => row.EntityType == AuditLog.HsDocumentEntity).SubjectName);
    }

    [Fact]
    [Trait("AC", "AC-23.9")]
    public async Task A_contract_event_is_named_after_its_candidate_until_assigned_then_after_its_employee()
    {
        var (items, candidateName, employeeName, onboardingId, assignedId) = await factory.InEmptyDatabaseAsync(async db =>
        {
            var start = DateTimeOffset.UtcNow.AddHours(-1);
            var candidate = DashboardSeed.AddCandidate(db, "Priya Sharma", CandidateStatus.Invited, start);
            var employee = await DashboardSeed.AddActiveEmployeeAsync(db, "Sam Taylor");
            var documents = Enumerable.Range(0, 2).Select(i =>
                Document.ForEmployee(employee.Id, DocumentTypeIds.EmploymentContracts, $"c{i}.pdf", "application/pdf", 1, $"key-{Guid.NewGuid():N}")).ToList();
            db.Documents.AddRange(documents);
            await db.SaveChangesAsync();
            var onboarding = Contract.CreateForCandidate(candidate.Id, "Agreement", documents[0].Id);
            var assigned = Contract.CreateForCandidate(candidate.Id, "Agreement", documents[1].Id);
            assigned.AssignToEmployee(employee.Id);
            db.Contracts.AddRange(onboarding, assigned);
            db.AuditLogs.AddRange(
                new AuditLog(AuditLog.ContractEntity, onboarding.Id, "Signed", null, null, null, "candidate", start.AddMinutes(1)),
                new AuditLog(AuditLog.ContractEntity, assigned.Id, "Signed", null, null, null, "candidate", start.AddMinutes(2)));
            await db.SaveChangesAsync();
            return (await new RecentActivityHandler(db, FakeMember.All).HandleAsync(CancellationToken.None), candidate.FullName, employee.FullName, onboarding.Id, assigned.Id);
        });

        Assert.Equal(candidateName, items.Single(row => row.EntityId == onboardingId).SubjectName);
        Assert.Equal(employeeName, items.Single(row => row.EntityId == assignedId).SubjectName);
    }
}
