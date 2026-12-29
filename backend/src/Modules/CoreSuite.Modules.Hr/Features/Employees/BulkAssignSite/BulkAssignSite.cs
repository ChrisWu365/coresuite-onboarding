using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Employees.BulkAssignSite;

/// <summary>One site, role and start date for many employees.</summary>
/// <param name="EmployeeIds">1 to 500 distinct employees; duplicates are ignored.</param>
/// <param name="SiteId">An active site.</param>
/// <param name="RoleAtSite">Optional, the same for everyone.</param>
/// <param name="StartDate">The same for everyone.</param>
/// <param name="ValidateOnly">When true, nothing is saved and the answer says what would happen.</param>
public sealed record BulkAssignSiteRequest(
    Guid[]? EmployeeIds, [property: JsonRequired] Guid SiteId, string? RoleAtSite,
    [property: JsonRequired] DateOnly StartDate, [property: JsonRequired] bool ValidateOnly);

public sealed class BulkAssignSiteValidator : AbstractValidator<BulkAssignSiteRequest>
{
    public BulkAssignSiteValidator()
    {
        RuleFor(request => request.EmployeeIds).BulkPeople();
        RuleFor(request => request.SiteId).AssignedSite();
        RuleFor(request => request.RoleAtSite).RoleAtSite();
        RuleFor(request => request.StartDate).AssignmentStart();
    }
}

public sealed class BulkAssignSiteHandler(HrDbContext db, ICurrentUser currentUser)
{
    /// <summary>The single assignment's rules, in its order.</summary>
    public static BulkOutcome Decide(BulkPersonFacts? person, DateOnly startDate, bool assigned) => person switch
    {
        null => BulkOutcome.NotFound,
        { Status: LifecycleStatus.Inactive } => BulkOutcome.HasLeft,
        { StartDate: { } own } when startDate < own => BulkOutcome.StartsLater,
        _ => assigned ? BulkOutcome.AlreadyAssigned : BulkOutcome.Done,
    };

    public async Task<Result<BulkResult>> HandleAsync(BulkAssignSiteRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        var ids = request.EmployeeIds!.Distinct().ToArray();
        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (site, open) = await ReadSiteAsync(request, ids, ct);
        if (site is null)
        {
            return Result.Failure<BulkResult>(EmployeeSiteErrors.UnknownSite);
        }

        if (!site.IsActive)
        {
            return Result.Failure<BulkResult>(EmployeeSite.InactiveSite);
        }

        var people = await db.ReadBulkPeopleAsync(ids, ct);
        var rows = await db.EmployeeSites.AsNoTracking()
            .Where(row => row.SiteId == site.Id && row.IsActive && ids.Contains(row.EmployeeId))
            .Select(row => new { row.EmployeeId, row.EndDate })
            .ToListAsync(ct);
        // An open row whose scheduled end has passed does not count, as for the single assignment.
        var assigned = rows.Where(row => !(row.EndDate < today)).Select(row => row.EmployeeId).ToHashSet();
        var result = BulkPeople.Answer(ids, people, (person, id) => Decide(person, request.StartDate, assigned.Contains(id)), 0);
        if (request.ValidateOnly)
        {
            return Result.Success(result);
        }

        var done = result.DoneIds();
        try
        {
            await CloseLapsedAsync(open, done, today, ct);
            await AssignAsync(site, done, request, actor, ct);
        }
        catch (PostgresException exception) when (exception is
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmployeeSiteConfiguration.UniqueActiveIndex,
        })
        {
            // The locks make this unreachable for ordinary requests; the index guarantees it whatever else writes the table.
            return Result.Failure<BulkResult>(EmployeeSiteErrors.AlreadyAssigned);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(result);
    }

    // Order: employees, then the site, then the assignments, as the single assignment, the offboarding and a deactivation.
    private async Task<(Site? Site, List<EmployeeSite> Open)> ReadSiteAsync(BulkAssignSiteRequest request, Guid[] ids, CancellationToken ct)
    {
        if (request.ValidateOnly)
        {
            return (await db.Sites.AsNoTracking().SingleOrDefaultAsync(row => row.Id == request.SiteId, ct), []);
        }

        await db.LockEmployeesForAssignmentAsync(ids, ct);
        var site = await db.LockSiteForUseAsync(request.SiteId, ct);
        return (site, await db.LockOpenAssignmentsOfEmployeesAtSiteAsync(ids, request.SiteId, ct));
    }

    // Saved before the insert: the unique index on open rows would otherwise refuse a valid new assignment.
    private async Task CloseLapsedAsync(List<EmployeeSite> open, Guid[] done, DateOnly today, CancellationToken ct)
    {
        var chosen = done.ToHashSet();
        var lapsed = open.Count(row => chosen.Contains(row.EmployeeId) && row.CloseIfLapsed(today));
        if (lapsed > 0)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    // Rows from the domain factory, written with one statement each: up to 500 people in a constant number of statements.
    private async Task AssignAsync(Site site, Guid[] done, BulkAssignSiteRequest request, string actor, CancellationToken ct)
    {
        if (done.Length == 0)
        {
            return;
        }

        var rows = done.Select(id => EmployeeSite.Create(id, site, request.RoleAtSite, request.StartDate)).ToList();
        var ids = rows.Select(row => row.Id).ToArray();
        var employees = rows.Select(row => row.EmployeeId).ToArray();
        var first = rows[0];
        var now = DateTimeOffset.UtcNow;
        // The audit columns as the interceptor stamps a new row.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.employee_sites (id, tenant_id, employee_id, site_id, role_at_site, start_date, is_active, created_at, created_by, updated_at, updated_by)
            SELECT row.id, {db.RequiredTenantId()}, row.employee_id, {first.SiteId}, {first.RoleAtSite}, {first.StartDate}, {first.IsActive}, {now}, {actor}, {now}, {actor}
            FROM unnest({ids}, {employees}) AS row(id, employee_id)
            """, ct);
        await db.InsertAuditLogsAsync(
            [.. done.Select(id => new AuditLog(AuditLog.EmployeeEntity, id, EmployeeAuditActions.SiteAssigned, null, null, site.Name, actor, now))], ct);
    }
}
