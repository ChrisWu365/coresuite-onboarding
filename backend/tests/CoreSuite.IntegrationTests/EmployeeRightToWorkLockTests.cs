using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 56, AC-56.9: two changes of one employee run one after the other, and neither loses the other's fields.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeRightToWorkLockTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<Employee> LockedAsync(HrDbContext db, Guid id) =>
        (await db.Employees.FromSql($"SELECT *, xmin FROM hr.employees WHERE id = {id} FOR UPDATE").ToListAsync()).Single();

    [Fact]
    [Trait("AC", "AC-56.9")]
    public async Task The_change_waits_for_the_employee_row()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();

        // FOR KEY SHARE does not stop an UPDATE of these columns, so only the handler's own lock can make the request wait.
        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR KEY SHARE"),
            () => admin.PutRightToWorkAsync(employee.Id, "NzCitizen", null, employee.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-56.9")]
    public async Task A_profile_change_in_progress_makes_the_stale_right_to_work_a_409()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();
        var version = (await GetDetailAsync(admin, employee.Id)).Version;

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                var row = await LockedAsync(db, employee.Id);
                row.UpdateProfile(row.FullName, row.Email, "Head chef", new EmployeeProfile(null, "021 000 111", null, null, null, null, row.StartDate));
                await db.SaveChangesAsync();
            },
            () => admin.PutRightToWorkAsync(employee.Id, "NzCitizen", null, version));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var stored = await factory.EmployeeAsync(employee.Id);
        Assert.Equal(("Head chef", (WorkRightsStatus?)null), (stored.PositionTitle, stored.WorkRightsStatus));
    }

    [Fact]
    [Trait("AC", "AC-56.9")]
    public async Task A_profile_change_waits_for_a_right_to_work_in_progress_and_keeps_it()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();
        var expiry = EmployeeSiteKit.NzToday().AddDays(20);
        var update = ValidUpdate();

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                var row = await LockedAsync(db, employee.Id);
                row.CorrectRightToWork(WorkRightsStatus.WorkVisa, expiry, EmployeeSiteKit.NzToday());
                await db.SaveChangesAsync();
            },
            () => PutAsync(admin, employee.Id, update));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = await factory.EmployeeAsync(employee.Id);
        Assert.Equal(
            ("Regional Manager", (WorkRightsStatus?)WorkRightsStatus.WorkVisa, (DateOnly?)expiry),
            (stored.PositionTitle, stored.WorkRightsStatus, stored.VisaExpiryDate));
    }
}
