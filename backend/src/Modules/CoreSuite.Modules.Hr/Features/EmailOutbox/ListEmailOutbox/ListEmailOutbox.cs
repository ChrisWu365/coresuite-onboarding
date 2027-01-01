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
        // The check constraint guarantees every job exactly one of an employee and a candidate, so one of the two joins matches.
        var items = await (
            from job in jobs
            join employee in db.Employees on job.EmployeeId equals employee.Id into employeeRows
            from employee in employeeRows.DefaultIfEmpty()
            join candidate in db.Candidates on job.CandidateId equals candidate.Id into candidateRows
            from candidate in candidateRows.DefaultIfEmpty()
            orderby job.CreatedAt descending, job.Id descending
            select new EmailOutboxItemResponse(
                job.Id, job.Kind, job.EmployeeId, job.CandidateId, employee != null ? employee.FullName : candidate!.FullName,
                job.Status, job.Attempts, EmailOutboxItemResponse.FailureText(job.LastError), job.CreatedAt, job.NextAttemptAt, job.SentAt))
            .Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync(ct);
        return Result.Success(new EmailOutboxPageResponse(items, total, page, PageSize));
    }
}
