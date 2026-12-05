using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.EmailOutbox.ListEmailOutbox;

public sealed class ListEmailOutboxHandler(HrDbContext db)
{
    public const int PageSize = 50;

    // Keeps (page - 1) * PageSize inside an int.
    public const int MaxPage = 1_000_000;

    /// <summary>One page of jobs, newest first, optionally of one status; a page past the end is empty with the real total.</summary>
    public async Task<Result<EmailOutboxPageResponse>> HandleAsync(EmailOutboxStatus? status, int page, CancellationToken ct)
    {
        if (page is < 1 or > MaxPage)
        {
            return Result.Failure<EmailOutboxPageResponse>(EmailOutboxErrors.PageInvalid);
        }

        var jobs = db.EmailOutbox.AsNoTracking().Where(job => status == null || job.Status == status);
        var total = await jobs.CountAsync(ct);
        // The foreign key guarantees every job an employee, so the inner join drops nothing.
        var items = await jobs
            .Join(db.Employees, job => job.EmployeeId, employee => employee.Id, (job, employee) => new { Job = job, employee.FullName })
            .OrderByDescending(row => row.Job.CreatedAt).ThenByDescending(row => row.Job.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(row => new EmailOutboxItemResponse(
                row.Job.Id, row.Job.Kind, row.Job.EmployeeId, row.FullName, row.Job.Status, row.Job.Attempts, row.Job.LastError,
                row.Job.CreatedAt, row.Job.NextAttemptAt, row.Job.SentAt))
            .ToListAsync(ct);
        return Result.Success(new EmailOutboxPageResponse(items, total, page, PageSize));
    }
}
