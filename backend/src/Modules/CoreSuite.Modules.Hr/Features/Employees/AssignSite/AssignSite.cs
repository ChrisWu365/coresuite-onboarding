using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Employees.AssignSite;

// Value types are required in the payload: a missing member must be rejected, not read as an empty Guid / date.
public sealed record AssignSiteRequest(
    [property: JsonRequired] Guid SiteId, string? RoleAtSite, [property: JsonRequired] DateOnly StartDate);

public sealed class AssignSiteValidator : AbstractValidator<AssignSiteRequest>
{
    public AssignSiteValidator()
    {
        RuleFor(request => request.SiteId).NotEmpty().WithMessage("Site is required.");
        RuleFor(request => request.RoleAtSite)
            .MaximumLength(EmployeeSite.RoleMaxLength)
            .WithMessage($"Role must be at most {EmployeeSite.RoleMaxLength} characters.");
        // A missing date binds to the default value.
        RuleFor(request => request.StartDate).NotEqual(default(DateOnly)).WithMessage("Start date is required.");
    }
}

public sealed class AssignSiteHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<EmployeeSiteResponse>> HandleAsync(Guid employeeId, AssignSiteRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Employee locked first, then the site shared: assignments of one employee run in turn, and a concurrent
        // deactivation of the site either commits before the read below (and refuses the assignment) or waits for
        // this transaction (and then ends the new assignment too).
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeErrors.NotFound);
        }

        if (employee.LifecycleStatus == LifecycleStatus.Inactive)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.EmployeeInactive);
        }

        var site = await db.LockSiteForUseAsync(request.SiteId, ct);
        if (site is null)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.UnknownSite);
        }

        // Future starts are allowed (hired ahead of time), but nobody works before their own start date.
        if (employee.StartDate is { } employeeStart && request.StartDate < employeeStart)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.StartBeforeEmployeeStart);
        }

        // An open row whose scheduled end has passed is closed (and saved) before the check: the stored flag only changes
        // when something writes the row, and the unique index on open rows would otherwise refuse a valid new assignment.
        // A scheduled end that has not passed stays open and is answered with already_assigned below (AC-26.15).
        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var lapsed = (await db.LockOpenAssignmentsAtSiteAsync(employeeId, site.Id, ct)).Count(row => row.CloseIfLapsed(today));
        if (lapsed > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        if (await db.EmployeeSites.AnyAsync(row => row.EmployeeId == employeeId && row.SiteId == site.Id && row.IsActive, ct))
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.AlreadyAssigned);
        }

        EmployeeSite assignment;
        try
        {
            assignment = EmployeeSite.Create(employeeId, site, request.RoleAtSite, request.StartDate);
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeSiteResponse>(exception.Error);
        }

        db.EmployeeSites.Add(assignment);
        db.AddEmployeeAction(employee, EmployeeAuditActions.SiteAssigned, actor, DateTimeOffset.UtcNow, site.Name);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmployeeSiteConfiguration.UniqueActiveIndex,
        })
        {
            // The lock makes this unreachable for ordinary requests; the index guarantees it whatever else writes the table.
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.AlreadyAssigned);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(EmployeeSiteResponse.From(assignment, site.Name, today));
    }
}
