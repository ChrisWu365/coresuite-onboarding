using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.EmailOutbox;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The counts, dashboard figures, activity, emails and history a user sees are made of their own tenant's rows (AC-29.15).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDashboardTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-29.15")]
    public async Task The_dashboard_figures_and_the_activity_feed_of_a_tenant_are_made_of_its_own_rows_only()
    {
        var (a, b) = await factory.TwoTenantsAsync();

        // Other tests retry failed jobs: make sure each tenant holds one now, so a count over both tenants cannot equal one tenant's.
        foreach (var tenant in new[] { a, b })
        {
            using var working = TenantScopeKit.Working(tenant.TenantId);
            await factory.AddJobAsync(tenant.EmployeeId, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);
        }

        foreach (var tenant in new[] { a, b })
        {
            var own = tenant.TenantId;
            var now = DateTimeOffset.UtcNow;
            var overview = (await tenant.Admin.GetFromJsonAsync<DashboardOverviewResponse>("/api/admin/dashboard/overview"))!;
            var counts = (await tenant.Admin.GetFromJsonAsync<AttentionCountsResponse>("/api/admin/dashboard/attention-counts"))!;
            var feed = (await tenant.Admin.GetFromJsonAsync<List<ActivityItem>>("/api/admin/dashboard/activity"))!;

            // The expected figures come from the tenant's rows named by tenant id, not through the query filter under test.
            var (active, offboarding, onboarding, activeSiteIds, employeeIds, failedEmails, needingYou, auditEntityIds) = await factory.OwnerQueryAsync(async db => (
                await Tenant(db.Employees, own).CountAsync(employee => employee.LifecycleStatus == LifecycleStatus.Active),
                await Tenant(db.Employees, own).CountAsync(employee => employee.LifecycleStatus == LifecycleStatus.OffboardingInProgress),
                await Tenant(db.Candidates, own).CountAsync(candidate => candidate.Status != CandidateStatus.Closed && candidate.Status != CandidateStatus.Active),
                await Tenant(db.Sites, own).Where(site => site.IsActive).Select(site => site.Id).ToListAsync(),
                await Tenant(db.Employees, own).Select(employee => employee.Id).ToListAsync(),
                await Tenant(db.EmailOutbox, own).CountAsync(job => job.Status == EmailOutboxStatus.Failed),
                await Tenant(db.Candidates, own).CountAsync(candidate =>
                    // AC-47.12, written out here rather than taken from the rule under test.
                    candidate.Status == CandidateStatus.PendingReview || candidate.Status == CandidateStatus.ReadyForActivation
                    || ((candidate.Status == CandidateStatus.Invited || candidate.Status == CandidateStatus.ContractReady || candidate.Status == CandidateStatus.ContractSigned)
                        && candidate.TokenExpiresAt <= now)),
                await Tenant(db.AuditLogs, own).Select(log => log.EntityId).Distinct().ToListAsync()));

            Assert.Equal(active, overview.Workforce.Active);
            Assert.Equal(offboarding, overview.Workforce.Offboarding);
            Assert.Equal(onboarding, overview.Workforce.Onboarding);
            Assert.Equal(activeSiteIds.Order(), overview.Sites.Select(site => site.SiteId).Order());
            Assert.Equal(overview.Workforce.NotAssigned, overview.Unassigned.Count);
            Assert.All(overview.Unassigned, person => Assert.Contains(person.Id, employeeIds));
            Assert.Equal(failedEmails, counts.FailedEmails);
            Assert.Equal(needingYou, counts.CandidatesNeedingYou);
            Assert.True(failedEmails > 0);
            Assert.NotEmpty(feed);
            Assert.All(feed, item => Assert.Contains(item.EntityId, auditEntityIds));
        }
    }

    // Only the rows of one tenant, by the tenant column itself (the shadow property), whatever the query filter does.
    private static IQueryable<T> Tenant<T>(DbSet<T> set, string tenantId) where T : class =>
        set.IgnoreQueryFilters().Where(row => EF.Property<string>(row, "TenantId") == tenantId);

    private async Task<Guid> FreshFailedJobAsync(TenantData tenant)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return await factory.AddJobAsync(tenant.EmployeeId, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);
    }

    // By tenant_id in the database, not through the query filter.
    private async Task<int> FailedJobsOfAsync(string tenantId)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM hr.email_outbox WHERE tenant_id = @t AND status = 'Failed'", connection);
        command.Parameters.AddWithValue("t", tenantId);
        return (int)(long)(await command.ExecuteScalarAsync())!;
    }

    [Fact]
    [Trait("AC", "AC-29.15")]
    public async Task The_outbox_list_and_an_employees_history_name_the_rows_of_their_own_tenant_only()
    {
        var (a, b) = await factory.TwoTenantsAsync();

        // The list shows the newest 50 jobs and an earlier test may have retried the scenario's job: a fresh failed job per tenant is on the page for sure.
        var freshA = await FreshFailedJobAsync(a);
        var freshB = await FreshFailedJobAsync(b);
        foreach (var (own, ownJob, otherJob, otherScenarioJob) in new[] { (a, freshA, freshB, b.OutboxJobId), (b, freshB, freshA, a.OutboxJobId) })
        {
            var page = (await own.Admin.GetFromJsonAsync<EmailOutboxPageResponse>("/api/admin/email-outbox?status=Failed"))!;
            Assert.Contains(page.Items, item => item.Id == ownJob);
            Assert.DoesNotContain(page.Items, item => item.Id == otherJob || item.Id == otherScenarioJob);
            Assert.Equal(await FailedJobsOfAsync(own.TenantId), page.TotalCount);
        }

        using var detail = await b.Admin.GetAsync($"/api/admin/employees/{b.EmployeeId}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.DoesNotContain(a.EmployeeId.ToString(), await detail.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
