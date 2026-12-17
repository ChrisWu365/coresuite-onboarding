using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The database refuses rows the entity would never produce, whatever writes the table.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeSiteConstraintTests(ApiFactory factory)
{
    private static readonly DateOnly Start = new(2027, 3, 1);

    private static Task<int> InsertAsync(HrDbContext db, Guid employeeId, Guid siteId, bool isActive, DateOnly? endDate) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.employee_sites (id, tenant_id, employee_id, site_id, role_at_site, start_date, end_date, is_active, created_at, updated_at)
            VALUES ({Guid.NewGuid()}, {DefaultTenant.Id}, {employeeId}, {siteId}, '', {Start}, {endDate}::date, {isActive}, now(), now())
            """);

    private static async Task AssertViolationAsync(Func<Task> action, string sqlState, string constraint)
    {
        var exception = await Assert.ThrowsAnyAsync<Exception>(action);
        var postgres = Assert.IsType<PostgresException>(exception is PostgresException ? exception : exception.InnerException);
        Assert.Equal(sqlState, postgres.SqlState);
        Assert.Equal(constraint, postgres.ConstraintName);
    }

    private async Task<(Guid EmployeeId, Guid SiteId)> NewPairAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        return ((await factory.NewEmployeeAsync(admin)).Id, (await admin.NewSiteAsync()).Id);
    }

    [Fact]
    [Trait("AC", "AC-26.10")]
    public async Task An_open_row_may_carry_a_scheduled_end_date()
    {
        var (employeeId, siteId) = await NewPairAsync();

        await factory.QueryAsync(db => InsertAsync(db, employeeId, siteId, true, Start.AddDays(1)));

        var row = Assert.Single(await factory.AssignmentsOfAsync(employeeId));
        Assert.True(row.IsActive);
        Assert.Equal(Start.AddDays(1), row.EndDate);
    }

    [Fact]
    public async Task An_inactive_row_without_an_end_date_is_refused()
    {
        var (employeeId, siteId) = await NewPairAsync();

        await AssertViolationAsync(
            () => factory.QueryAsync(db => InsertAsync(db, employeeId, siteId, false, null)),
            PostgresErrorCodes.CheckViolation, "ck_employee_sites_active_matches_end");
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public async Task An_update_that_closes_a_row_without_an_end_date_is_refused()
    {
        var (employeeId, siteId) = await NewPairAsync();
        await factory.QueryAsync(db => InsertAsync(db, employeeId, siteId, true, null));

        await AssertViolationAsync(
            () => factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
                $"UPDATE hr.employee_sites SET is_active = false WHERE employee_id = {employeeId}")),
            PostgresErrorCodes.CheckViolation, "ck_employee_sites_active_matches_end");
    }

    [Fact]
    public async Task An_end_date_before_the_start_date_is_refused()
    {
        var (employeeId, siteId) = await NewPairAsync();

        await AssertViolationAsync(
            () => factory.QueryAsync(db => InsertAsync(db, employeeId, siteId, false, Start.AddDays(-1))),
            PostgresErrorCodes.CheckViolation, "ck_employee_sites_end_after_start");
    }

    [Fact]
    public async Task A_second_active_row_for_the_same_employee_and_site_is_refused_but_an_ended_one_is_not()
    {
        var (employeeId, siteId) = await NewPairAsync();
        await factory.QueryAsync(db => InsertAsync(db, employeeId, siteId, true, null));
        await factory.QueryAsync(db => InsertAsync(db, employeeId, siteId, false, Start));

        await AssertViolationAsync(
            () => factory.QueryAsync(db => InsertAsync(db, employeeId, siteId, true, null)),
            PostgresErrorCodes.UniqueViolation, "ux_employee_sites_active");
    }

    [Fact]
    public async Task A_duplicate_active_row_written_behind_the_handlers_back_is_answered_with_409()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.OwnerTenantDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // With foreign-key triggers off, the raw insert takes no lock on the employee or site rows, so the handler
        // gets past its own lock and its duplicate check (the row is uncommitted) and meets the unique index.
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await InsertAsync(db, employee.Id, site.Id, true, null);

        var request = AssignAsync(admin, employee.Id, AssignBody(site.Id));
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The assignment finished although an uncommitted active row held the unique index entry.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "status"));
        Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }
}
