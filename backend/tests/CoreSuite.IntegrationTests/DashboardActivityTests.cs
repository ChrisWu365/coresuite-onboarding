using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Activity;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.DashboardKit;
using static CoreSuite.IntegrationTests.EmployeeActivationKit;

namespace CoreSuite.IntegrationTests;

[Collection(SharedApiDefinition.Name)]
public class DashboardActivityTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.16")]
    public async Task At_most_twenty_rows_are_returned_newest_first_matching_the_audit_table()
    {
        using var admin = await AdminAsync();
        // Enough rows that the limit applies whatever else the shared database holds.
        for (var i = 0; i < 3; i++)
        {
            await factory.NewSignedEmployeeAsync(admin);
        }

        var activity = await ActivityAsync(admin);

        Assert.Equal(RecentActivityHandler.Limit, activity.Count);
        var expected = await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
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
        const string secret = "Secret-override-reason-4711";
        await ActivateOkAsync(admin, employee.Id, new { overrideReason = secret });
        var stored = (await factory.ActivationAuditAsync(employee.Id)).Single();
        Assert.Contains(secret, stored.Reason);

        using var response = await admin.GetAsync(ActivityUrl);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains(employee.Id.ToString(), body);
        Assert.DoesNotContain(secret, body, StringComparison.Ordinal);
        Assert.DoesNotContain("reason", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fromStatus", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("toStatus", body, StringComparison.OrdinalIgnoreCase);
        var item = (await response.Content.ReadFromJsonAsync<List<ActivityItem>>())!.First(row => row.EntityId == employee.Id);
        Assert.Equal(EmployeeAuditActions.Activated, item.Action);
        Assert.Equal(AuditLog.EmployeeEntity, item.EntityType);
        Assert.False(string.IsNullOrEmpty(item.Actor));
    }

    [Fact]
    [Trait("AC", "AC-06.16")]
    public async Task With_no_audit_rows_the_list_is_empty_and_fewer_than_twenty_are_all_returned()
    {
        var (empty, three) = await factory.InEmptyDatabaseAsync(
            async db =>
            {
                var none = await new RecentActivityHandler(db).HandleAsync(CancellationToken.None);
                db.AuditLogs.AddRange(Enumerable.Range(0, 3).Select(i =>
                    new AuditLog(AuditLog.EmployeeEntity, Guid.NewGuid(), "Probe", null, null, null, "actor", DateTimeOffset.UtcNow.AddMinutes(i))));
                await db.SaveChangesAsync();
                return (none, await new RecentActivityHandler(db).HandleAsync(CancellationToken.None));
            });

        Assert.Empty(empty);
        Assert.Equal(3, three.Count);
        Assert.Equal(three.OrderByDescending(row => row.OccurredAt).Select(row => row.OccurredAt), three.Select(row => row.OccurredAt));
    }
}
