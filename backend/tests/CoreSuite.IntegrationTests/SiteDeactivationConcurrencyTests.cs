using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An assignment and a deactivation of the same site never leave an active assignment on an inactive site.</summary>
[Collection(SharedApiDefinition.Name)]
public class SiteDeactivationConcurrencyTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-01.33")]
    public async Task Concurrent_assignments_and_a_deactivation_never_leave_an_active_assignment_on_an_inactive_site()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        for (var round = 0; round < 5; round++)
        {
            var site = await factory.NewSiteAsync(admin);
            var employees = new[] { await factory.NewEmployeeAsync(admin), await factory.NewEmployeeAsync(admin), await factory.NewEmployeeAsync(admin) };

            var responses = await Task.WhenAll(
                employees.Select(employee => AssignAsync(admin, employee.Id, AssignBody(site.Id)))
                    .Append(SetActiveAsync(admin, site.Id, isActive: false, endActiveAssignments: true)));

            try
            {
                // Each assignment either committed first (and was ended by the deactivation) or was refused.
                Assert.All(responses.Take(3), response => Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict));
                Assert.Equal(HttpStatusCode.OK, responses[3].StatusCode);
                var activeOnInactive = await factory.QueryAsync(db => db.EmployeeSites.AsNoTracking()
                    .CountAsync(row => row.SiteId == site.Id && row.IsActive));
                Assert.Equal(0, activeOnInactive);
            }
            finally
            {
                foreach (var response in responses)
                {
                    response.Dispose();
                }
            }
        }
    }

    [Fact]
    [Trait("AC", "AC-01.33")]
    public async Task Deactivating_waits_for_an_assignment_that_holds_the_site_lock()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var site = await factory.NewSiteAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // What an assignment in flight holds: a shared lock on the site row.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.sites WHERE id = {site.Id} FOR SHARE");

        var request = SetActiveAsync(admin, site.Id, isActive: false);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The deactivation finished while an assignment held the site's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-01.33")]
    public async Task Ending_waits_for_a_concurrent_end_of_the_assignment_and_is_then_refused_as_already_ended()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await factory.NewSiteAsync(admin)).Id);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // What a site deactivation in flight does to the row: it ends it and holds the row lock until it commits.
        await db.Database.ExecuteSqlAsync(
            $"UPDATE hr.employee_sites SET is_active = false, end_date = '2025-03-15' WHERE id = {assignment.Id}");

        var request = EndAsync(admin, employee.Id, assignment.Id, "2025-04-01");
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The end finished while another transaction held the assignment's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(new DateOnly(2025, 3, 15), Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).EndDate);
    }

    [Fact]
    [Trait("AC", "AC-01.33")]
    public async Task An_end_and_a_deactivation_racing_for_one_assignment_end_it_exactly_once()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        for (var round = 0; round < 5; round++)
        {
            var site = await factory.NewSiteAsync(admin);
            var employee = await factory.NewEmployeeAsync(admin);
            var assignment = await AssignOkAsync(admin, employee.Id, site.Id);

            var responses = await Task.WhenAll(
                EndAsync(admin, employee.Id, assignment.Id, "2025-04-01"),
                SetActiveAsync(admin, site.Id, isActive: false, endActiveAssignments: true));

            try
            {
                // Either the end came first (200) and the deactivation skipped the row, or it lost (409 already ended).
                Assert.True(responses[0].StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict);
                Assert.Equal(HttpStatusCode.OK, responses[1].StatusCode);
                Assert.False(Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).IsActive);
                var audit = await factory.EmployeeAuditAsync(employee.Id);
                Assert.Equal(1, audit.Count(log => log.Action == EmployeeAuditActions.SiteAssignmentEnded));
            }
            finally
            {
                foreach (var response in responses)
                {
                    response.Dispose();
                }
            }
        }
    }
}
