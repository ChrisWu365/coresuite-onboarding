using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.SensitiveViews;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// The step before the first byte: <c>Prepared</c> becomes <c>Running</c> and every candidate and employee gets an entry in the
/// view log, in one short transaction. The entries take key-share locks on all people, so it gives up after 2 seconds, lets go
/// and tries again: waiting for one person's record never holds up the others for longer (AC-51.14).
/// </summary>
internal sealed class ExportStart(IServiceScopeFactory scopes, ExportLimits limits)
{
    private const string Item = "Company data export";

    public async Task<Result> RunAsync(string tenantId, Guid exportId, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= limits.LockTries; attempt++)
        {
            var outcome = Result.Success();
            try
            {
                await TenantScope.RunAsync(scopes, tenantId, async provider =>
                    outcome = await OnceAsync(provider.GetRequiredService<HrDbContext>(), exportId, ct));
                return outcome;
            }
            catch (Exception exception) when (IsTimeout(exception))
            {
                await Task.Delay(limits.LockRetryDelay, ct);
            }
        }

        return Result.Failure(DataExportErrors.ServerBusy);
    }

    private static async Task<Result> OnceAsync(HrDbContext db, Guid exportId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Both: a lock timeout counts per lock, so waits for several people would add up.
        await db.Database.ExecuteSqlAsync($"SET LOCAL lock_timeout = '2s'", ct);
        await db.Database.ExecuteSqlAsync($"SET LOCAL statement_timeout = '2s'", ct);
        var export = await db.LockDataExportAsync(exportId, ct);
        var now = DateTimeOffset.UtcNow;
        if (export is null)
        {
            return Result.Failure(DataExportErrors.NotFound);
        }

        try
        {
            export.Start(now);
        }
        catch (DomainException exception)
        {
            return Result.Failure(exception.Error);
        }

        await LogViewsAsync(db, export, now, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success();
    }

    // Set-based, and in the order candidates then employees, by id: activation locks them in that order too.
    private static async Task LogViewsAsync(HrDbContext db, DataExports.DataExport export, DateTimeOffset now, CancellationToken ct)
    {
        var candidates = await db.Candidates.OrderBy(row => row.Id).Select(row => row.Id).ToListAsync(ct);
        var employees = await db.Employees.OrderBy(row => row.Id).Select(row => row.Id).ToListAsync(ct);
        SensitiveView View(Guid? candidate, Guid? employee) => SensitiveView.Create(
            export.RequestedBy, export.RequestedByEmail, candidate, employee, personal: true, health: true, pay: true, Item, purpose: null, now);
        var views = candidates.Select(id => View(id, null)).Concat(employees.Select(id => View(null, id))).ToList();

        var ids = views.Select(view => view.Id).ToArray();
        var ofCandidates = views.Select(view => view.CandidateId).ToArray();
        var ofEmployees = views.Select(view => view.EmployeeId).ToArray();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.sensitive_views (id, tenant_id, viewer_id, viewer_email, candidate_id, employee_id, personal, health, pay, item, viewed_at)
            SELECT row.id, {db.RequiredTenantId()}, {export.RequestedBy}, {export.RequestedByEmail}, row.candidate_id, row.employee_id,
                   true, true, true, {Item}, {now}
            FROM unnest({ids}, {ofCandidates}, {ofEmployees}) WITH ORDINALITY AS row(id, candidate_id, employee_id, n)
            ORDER BY row.n
            """, ct);
    }

    // A lock or statement timeout, or a deadlock, also when EF wraps it. A deadlock can happen with the deletion of the company:
    // this step holds the export row and waits for people, the deletion the other way round.
    private static bool IsTimeout(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is PostgresException
                {
                    SqlState: PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.QueryCanceled or PostgresErrorCodes.DeadlockDetected,
                })
            {
                return true;
            }
        }

        return false;
    }
}
