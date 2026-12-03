using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Employees.AssignSite;

public sealed record AssignSiteRequest(Guid SiteId, string? RoleAtSite, DateOnly StartDate);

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
        // deactivation of the site either commits before the read below (and refuses the assignment) or waits for it.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeErrors.NotFound);
        }

        var site = (await db.Sites.FromSql($"SELECT * FROM hr.sites WHERE id = {request.SiteId} FOR SHARE").ToListAsync(ct)).SingleOrDefault();
        if (site is null)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.UnknownSite);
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
            return Result.Failure<EmployeeSiteResponse>(exception.Message);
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
        return Result.Success(EmployeeSiteResponse.From(assignment, site.Name));
    }
}
