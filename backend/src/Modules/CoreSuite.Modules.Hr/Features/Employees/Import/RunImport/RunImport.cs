using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Employees.Import.RunImport;

/// <summary>The multipart form of an import: the <c>file</c> part and the <c>previewHash</c> field of its preview.</summary>
public sealed class RunImportRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }

    [FromForm(Name = "previewHash")]
    public string? PreviewHash { get; init; }
}

public sealed class RunImportValidator : AbstractValidator<RunImportRequest>
{
    public RunImportValidator()
    {
        RuleFor(request => request.File).SpreadsheetFile();
        RuleFor(request => request.PreviewHash).NotEmpty().WithMessage("Check the file before you import it.");
    }
}

/// <summary>Imports a previewed file: everything or nothing, and only when the result is still the previewed one.</summary>
public sealed partial class RunImportHandler(
    HrDbContext db, ImportPlanner planner, ICurrentUser currentUser, OfficeParsing parsing, ILogger<RunImportHandler> logger)
{
    public async Task<Result<EmployeeImportResult>> HandleAsync(RunImportRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        var content = await ImportContent.ReadAsync(request.File!, ct);
        var read = await parsing.ReadSheetAsync(content, ct);
        if (!read.IsSuccess)
        {
            return Result.Failure<EmployeeImportResult>(read.Error);
        }

        // Lock order: the company's import, then the emails of the file, then (inside the planner) the sites it names. Every
        // other path takes one email lock and waits for no second one, so there is no deadlock.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({db.RequiredTenantId()} || ':employee-import', 0))", ct);
        await db.LockEmailsAsync(read.Value.Rows.Select(row => row.Email).OfType<string>(), ct);

        var now = DateTimeOffset.UtcNow;
        var today = WorkCalendar.Today(now);
        var plan = await planner.BuildAsync(read.Value, today, forUse: true, ct);
        // Before the row errors: a changed situation is always 409, never a confusing 400 (AC-54.20, AC-54.22).
        if (plan.Preview(content, today).PreviewHash != request.PreviewHash)
        {
            return Result.Failure<EmployeeImportResult>(ImportErrors.PreviewChanged);
        }

        if (plan.WithErrors > 0)
        {
            return Result.Failure<EmployeeImportResult>(ImportErrors.RowsWithErrors);
        }

        var imported = plan.ToImport.Count();
        if (imported == 0)
        {
            return Result.Failure<EmployeeImportResult>(ImportErrors.NothingToImport);
        }

        var siteIds = plan.ToImport.Select(row => row.SiteId).OfType<Guid>().Distinct().ToList();
        var existing = await db.Sites.Where(site => siteIds.Contains(site.Id)).ToListAsync(ct);
        var created = db.AddImport(plan, existing, actor, now, today);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmployeeConfiguration.UniqueEmailIndex or SiteConfiguration.UniqueNameIndex,
        })
        {
            // Written by someone who takes none of the locks above, such as a site created by hand. Nothing is stored.
            return Result.Failure<EmployeeImportResult>(ImportErrors.PreviewChanged);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        var result = new EmployeeImportResult(imported, plan.Skipped, created);
        var tenantId = db.RequiredTenantId();
        LogImported(logger, result.Imported, result.Skipped, created.Count, tenantId);
        return Result.Success(result);
    }

    // Counts only: never a file name, a heading or a value.
    [LoggerMessage(Level = LogLevel.Information, Message = "Imported {Imported} employees, skipped {Skipped}, created {Sites} sites for tenant {TenantId}")]
    private static partial void LogImported(ILogger logger, int imported, int skipped, int sites, string tenantId);
}
