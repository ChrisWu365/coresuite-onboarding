using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

/// <summary>The tasks about compliance and delivery: visas and the right to work, failed emails, contracts and H&amp;S acknowledgements.</summary>
internal sealed class ComplianceTasks(HrDbContext db, ICurrentMember member)
{
    // Each task belongs to one area and is looked up only when the member may read it: no query runs for the others (AC-31.10).
    // The visa task states an expiry date and whom it concerns, so it also needs sensitive_data.read (AC-31.22).
    public async Task<IReadOnlyList<DashboardTask>> LoadAsync(DateOnly today, CancellationToken ct)
    {
        // One read for both visa tasks (AC-56.19), and none for a member who may not see them.
        var visas = member.Has(PermissionKey.EmployeesRead) && member.Has(PermissionKey.SensitiveDataRead)
            ? await EmployeeTaskQueries.WithVisaDateAsync(db, ct)
            : [];
        // Right to work and a passed last day are records a limited member does not see (AC-55.17).
        var records = member.Has(PermissionKey.EmployeesRead) && !member.SiteLimited;
        return TaskRows.Order(
            RightToWorkTasks.VisaExpired(visas, today),
            records ? await LastDayPassedAsync(today, ct) : null,
            member.Has(PermissionKey.EmailsRead) ? await EmailFailedAsync(ct) : null,
            RightToWorkTasks.VisaExpiresSoon(visas, today),
            member.Has(PermissionKey.ContractsRead) ? await ContractsAwaitingAsync(today, ct) : null,
            member.Has(PermissionKey.HsRead) ? await HsOutstandingAsync(ct) : null,
            member.Has(PermissionKey.HsRead) ? await HsMissingAsync(ct) : null,
            records ? await RightToWorkTasks.MissingAsync(db, ct) : null);
    }

    private async Task<DashboardTask?> LastDayPassedAsync(DateOnly today, CancellationToken ct)
    {
        var passed = EmployeeTaskQueries.LastDayPassed(db, today);
        var count = await passed.CountAsync(ct);
        if (count == 0)
        {
            return null;
        }

        var oldest = await passed.OrderBy(employee => employee.OffboardingDate).ThenBy(employee => employee.Id)
            .Take(TaskRows.MaxNames)
            .Select(employee => new { employee.Id, employee.FullName, employee.OffboardingDate })
            .ToListAsync(ct);
        // Waiting since the last day: midnight UTC of that date is the same calendar date in New Zealand.
        return TaskRows.Build(
            DashboardTaskKind.LastDayPassed, overdue: true,
            [.. oldest.Select(row => new TaskSubject(
                row.Id, row.FullName, new DateTimeOffset(row.OffboardingDate!.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)))],
            total: count);
    }

    private async Task<DashboardTask?> EmailFailedAsync(CancellationToken ct)
    {
        // Failed jobs are unbounded, so the count is taken in SQL and only the rows a task row shows (the oldest names) are read.
        var failed = db.EmailOutbox.AsNoTracking().Where(job => job.Status == EmailOutboxStatus.Failed);
        var count = await failed.CountAsync(ct);
        if (count == 0)
        {
            return null;
        }

        var jobs = await failed
            .OrderBy(job => job.CreatedAt).ThenBy(job => job.Id)
            .Take(TaskRows.MaxNames)
            .Select(job => new { job.Id, job.EmployeeId, job.CandidateId, job.CreatedAt })
            .ToListAsync(ct);
        var employeeIds = jobs.Select(job => job.EmployeeId).OfType<Guid>().ToList();
        var candidateIds = jobs.Select(job => job.CandidateId).OfType<Guid>().ToList();
        var employeeNames = await db.Employees.AsNoTracking().Where(employee => employeeIds.Contains(employee.Id))
            .ToDictionaryAsync(employee => employee.Id, employee => employee.FullName, ct);
        var candidateNames = await db.Candidates.AsNoTracking().Where(candidate => candidateIds.Contains(candidate.Id))
            .ToDictionaryAsync(candidate => candidate.Id, candidate => candidate.FullName, ct);
        var subjects = jobs.Select(job => new TaskSubject(
            job.Id,
            (job.EmployeeId is { } employee ? employeeNames.GetValueOrDefault(employee) : candidateNames.GetValueOrDefault(job.CandidateId ?? Guid.Empty)) ?? "Unknown",
            job.CreatedAt)).ToList();
        // The kind is named only when every failed job is of it; the row then reads "<kind> to <name>" for a single job.
        var kinds = await failed.Select(job => job.Kind).Distinct().Take(2).ToListAsync(ct);
        return TaskRows.Build(DashboardTaskKind.EmailFailed, overdue: true, subjects, linksToSubject: false, detail: kinds.Count == 1 ? kinds[0].ToString() : null, total: count);
    }

    private async Task<DashboardTask?> ContractsAwaitingAsync(DateOnly today, CancellationToken ct)
    {
        var open = await EmployeeTaskQueries.ContractsAwaitingAsync(db, today, ct);
        var employeeIds = open.Select(row => row.EmployeeId).ToList();
        var names = await db.Employees.AsNoTracking().Where(employee => employeeIds.Contains(employee.Id))
            .ToDictionaryAsync(employee => employee.Id, employee => employee.FullName, ct);
        return TaskRows.Build(
            DashboardTaskKind.ContractsAwaitingSignature, overdue: false,
            [.. open.Select(row => new TaskSubject(row.EmployeeId, names.GetValueOrDefault(row.EmployeeId) ?? "Unknown", row.Since))]);
    }

    private async Task<DashboardTask?> HsOutstandingAsync(CancellationToken ct)
    {
        // Counted and grouped in SQL: every active employee can be here.
        var rows = EmployeeTaskQueries.HsOutstanding(db);
        var count = await rows.Select(row => row.EmployeeId).Distinct().CountAsync(ct);
        if (count == 0)
        {
            return null;
        }

        var oldest = await rows.GroupBy(row => row.EmployeeId)
            .Select(group => new { Id = group.Key, Name = group.Select(row => row.FullName).First(), Since = group.Min(row => row.AssignedAt) })
            .OrderBy(group => group.Since).ThenBy(group => group.Id)
            .Take(TaskRows.MaxNames)
            .ToListAsync(ct);
        var documents = await rows.Select(row => new { row.DocumentId, row.Title, row.DocumentVersion }).Distinct().Take(2).ToListAsync(ct);
        return TaskRows.Build(
            DashboardTaskKind.HsOutstanding, overdue: false, [.. oldest.Select(row => new TaskSubject(row.Id, row.Name, row.Since))],
            detail: HsDetail.Describe(documents.Select(row => (row.DocumentId, row.Title, row.DocumentVersion))), total: count);
    }

    private async Task<DashboardTask?> HsMissingAsync(CancellationToken ct)
    {
        var missing = EmployeeTaskQueries.MissingMandatoryHs(db);
        var count = await missing.CountAsync(ct);
        if (count == 0)
        {
            return null;
        }

        var oldest = await missing.OrderBy(employee => employee.CreatedAt).ThenBy(employee => employee.Id)
            .Take(TaskRows.MaxNames)
            .Select(employee => new { employee.Id, employee.FullName, employee.CreatedAt })
            .ToListAsync(ct);
        return TaskRows.Build(
            DashboardTaskKind.HsMissing, overdue: false, [.. oldest.Select(row => new TaskSubject(row.Id, row.FullName, row.CreatedAt))],
            total: count);
    }
}
