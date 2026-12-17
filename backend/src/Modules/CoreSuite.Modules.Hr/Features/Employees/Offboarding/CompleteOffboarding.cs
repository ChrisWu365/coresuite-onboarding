using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.Offboarding;

public sealed class CompleteOffboardingHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member)
{
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid employeeId, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Lock order employee -> sites -> assignments. A second completer waits on the employee row, then sees
        // Inactive and is refused, so the assignments are ended exactly once.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        var from = employee.LifecycleStatus;
        try
        {
            employee.CompleteOffboarding();
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeDetail>(exception.Error);
        }

        // Sites are share-locked before the assignments, as a site deactivation does (site, then its assignments).
        // The ids come from an unlocked read; the locked read below is the one that is acted on. The read is
        // race-free: the only writer that adds an assignment (AssignSite) takes this employee's lock first, so no
        // row can appear in between; a concurrent site deactivation can only end rows (at worst a spare share lock).
        var siteIds = await db.EmployeeSites.AsNoTracking()
            .Where(row => row.EmployeeId == employeeId && row.IsActive)
            .Select(row => row.SiteId)
            .Distinct()
            .ToArrayAsync(ct);
        await db.LockSitesForUseAsync(siteIds, ct);
        // A row whose scheduled end has passed is already over: it is closed quietly (no audit row, end date kept), as
        // a site deactivation does (AC-26.11).
        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var assignments = (await db.LockActiveAssignmentsOfEmployeeAsync(employeeId, ct)).Where(row => !row.CloseIfLapsed(today)).ToList();

        var now = DateTimeOffset.UtcNow;
        var assignedSiteIds = assignments.Select(row => row.SiteId).ToArray();
        var siteNames = await db.Sites.AsNoTracking()
            .Where(site => assignedSiteIds.Contains(site.Id))
            .ToDictionaryAsync(site => site.Id, site => site.Name, ct);
        db.AddEmployeeTransition(employee, EmployeeAuditActions.OffboardingCompleted, from, actor, now);
        foreach (var assignment in assignments)
        {
            // Close keeps an earlier scheduled end and never ends before the start.
            assignment.Close(employee.OffboardingDate!.Value);
            db.AddEmployeeAction(employee, EmployeeAuditActions.SiteAssignmentEnded, actor, now, siteNames[assignment.SiteId]);
        }

        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.BuildDetailAsync(employee, DetailAccess.Of(member), ct));
    }
}
