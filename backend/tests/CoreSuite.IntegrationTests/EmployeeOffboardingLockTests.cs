using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Every row lock of the offboarding handlers, seen from a second connection that holds the row: the request must wait.
/// Where the request updates the held row itself without changing a key, <c>FOR KEY SHARE</c> is held (a stronger lock
/// would also block the request's own UPDATE and pass without the handler's lock).
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeOffboardingLockTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.6")]
    public async Task Starting_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR KEY SHARE"),
            () => StartOffboardingAsync(admin, employee.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-06.12")]
    public async Task Completing_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewOffboardingEmployeeAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR KEY SHARE"),
            () => CompleteOffboardingAsync(admin, employee.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-06.12")]
    public async Task Completing_waits_for_a_site_that_is_being_changed()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        await AssignOkAsync(admin, employee.Id, site.Id);
        await StartOffboardingOkAsync(admin, employee.Id);

        // The handler only share-locks the site and never updates it, so a plain FOR UPDATE is the right holder here.
        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.sites WHERE id = {site.Id} FOR UPDATE"),
            () => CompleteOffboardingAsync(admin, employee.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-06.12")]
    public async Task Completing_waits_for_the_assignment_lock_and_does_not_end_an_assignment_ended_meanwhile()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        var assignment = await AssignOkAsync(admin, employee.Id, site.Id);
        await StartOffboardingOkAsync(admin, employee.Id);

        // What a site deactivation does to the row, left uncommitted: the request must wait, then find nothing left to end.
        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"UPDATE hr.employee_sites SET is_active = false, end_date = '2026-01-15' WHERE id = {assignment.Id}"),
            () => CompleteOffboardingAsync(admin, employee.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.Equal(new DateOnly(2026, 1, 15), row.EndDate);
        Assert.Empty(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.SiteAssignmentEnded));
        Assert.Equal(LifecycleStatus.Inactive, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-06.12")]
    public async Task Completing_waits_for_an_assignment_row_that_is_held_by_another_transaction()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        var assignment = await AssignOkAsync(admin, employee.Id, site.Id);
        await StartOffboardingOkAsync(admin, employee.Id);

        // KEY SHARE conflicts only with FOR UPDATE; the request's own UPDATE (no key change) passes it.
        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employee_sites WHERE id = {assignment.Id} FOR KEY SHARE"),
            () => CompleteOffboardingAsync(admin, employee.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).IsActive);
    }
}
