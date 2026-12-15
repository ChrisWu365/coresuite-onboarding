using System.Globalization;
using System.Net;
using CoreSuite.Modules.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Assignments run in turn with the changes they depend on, and the database refuses a duplicate that slips through.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeSitesConcurrencyTests(ApiFactory factory)
{
    [Fact]
    public async Task Two_concurrent_assignments_to_the_same_site_create_one_row()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();

        var responses = await Task.WhenAll(
            AssignAsync(admin, employee.Id, AssignBody(site.Id)),
            AssignAsync(admin, employee.Id, AssignBody(site.Id)));

        try
        {
            Assert.Equal(
                [HttpStatusCode.Created, HttpStatusCode.Conflict],
                responses.Select(response => response.StatusCode).Order());
            Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Assigning_waits_for_a_concurrent_deactivation_of_the_site_and_is_then_refused()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // The deactivation takes a NO KEY UPDATE lock on the site row, which only the handler's FOR SHARE read
        // conflicts with (the key-share lock of the inserted row's foreign key does not).
        await db.Database.ExecuteSqlAsync($"UPDATE hr.sites SET is_active = false WHERE id = {site.Id}");

        var request = AssignAsync(admin, employee.Id, AssignBody(site.Id));
        HttpResponseMessage response;
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The assignment finished while a deactivation of the site was still uncommitted.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        using (response)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        Assert.Empty(await factory.AssignmentsOfAsync(employee.Id));
    }

    [Fact]
    public async Task Ending_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // NO KEY UPDATE conflicts with the handler's FOR UPDATE but not with the key-share lock of the audit row's
        // writes, so only the handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR NO KEY UPDATE");

        var request = EndAsync(admin, employee.Id, assignment.Id);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The end finished while another transaction held the employee's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Assigning_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // NO KEY UPDATE conflicts with the handler's FOR UPDATE but not with the key-share lock the foreign key of an
        // inserted assignment takes, so only the handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR NO KEY UPDATE");

        var request = AssignAsync(admin, employee.Id, AssignBody(site.Id));
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The assignment finished while another transaction held the employee's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public async Task Assigning_waits_for_the_row_lock_of_a_lapsed_open_assignment_of_the_same_site()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        var assignment = await AssignOkAsync(admin, employee.Id, site.Id);
        (await EndAsync(admin, employee.Id, assignment.Id, NzToday().AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))).Dispose();
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.employee_sites SET end_date = {NzToday().AddDays(-1)} WHERE id = {assignment.Id}"));

        // FOR KEY SHARE does not block the handler's own UPDATE of the row (no key column changes), only its FOR UPDATE lock.
        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employee_sites WHERE id = {assignment.Id} FOR KEY SHARE"),
            () => AssignAsync(admin, employee.Id, AssignBody(site.Id)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, (await factory.AssignmentsOfAsync(employee.Id)).Count);
    }
}
