using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

/// <summary>The tasks about compliance and delivery: expired visas, failed emails, contracts and H&amp;S acknowledgements.</summary>
internal sealed class ComplianceTasks(HrDbContext db, ICurrentMember member)
{
    // Each task belongs to one area and is looked up only when the member may read it: no query runs for the others (AC-31.10).
    // The visa task states an expiry date and whom it concerns, so it also needs sensitive_data.read (AC-31.22).
    public async Task<IReadOnlyList<DashboardTask>> LoadAsync(DateOnly today, CancellationToken ct) =>
        TaskRows.Order(
            member.Has(PermissionKey.EmployeesRead) && member.Has(PermissionKey.SensitiveDataRead) ? await VisaExpiredAsync(today, ct) : null,
            member.Has(PermissionKey.EmployeesRead) ? await LastDayPassedAsync(today, ct) : null,
            member.Has(PermissionKey.EmailsRead) ? await EmailFailedAsync(ct) : null,
            member.Has(PermissionKey.ContractsRead) ? await ContractsAwaitingAsync(today, ct) : null,
            member.Has(PermissionKey.HsRead) ? await HsOutstandingAsync(ct) : null);

    private async Task<DashboardTask?> VisaExpiredAsync(DateOnly today, CancellationToken ct)
    {
        // The visa expiry is encrypted at rest, so it cannot be compared in SQL: the employees who can still work or are leaving
        // are read (which decrypts them in memory) and filtered here. Only a lapsed date counts, there is no warning ahead of it.
        var employees = await db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus == LifecycleStatus.Active || employee.LifecycleStatus == LifecycleStatus.OffboardingInProgress)
            .ToListAsync(ct);
        var expired = employees
            .Where(employee => employee.VisaExpiryDate is { } expiry && expiry < today)
            .OrderBy(employee => employee.VisaExpiryDate).ThenBy(employee => employee.Id)
            .ToList();
        // No expiry date (AC-41.7): the task names the person, and the date is a full value that leaves the server only through the log.
        return TaskRows.Build(
            DashboardTaskKind.VisaExpired, overdue: true, [.. expired.Select(employee => new TaskSubject(employee.Id, employee.FullName, null))],
            linksToSubject: true);
    }

    private async Task<DashboardTask?> LastDayPassedAsync(DateOnly today, CancellationToken ct)
    {
        // Past means before today in New Zealand: on the last day itself the person still works.
        var passed = db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus == LifecycleStatus.OffboardingInProgress && employee.OffboardingDate < today);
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
            linksToSubject: true, total: count);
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
        return TaskRows.Build(DashboardTaskKind.EmailFailed, overdue: true, subjects, detail: kinds.Count == 1 ? kinds[0].ToString() : null, total: count);
    }

    private async Task<DashboardTask?> ContractsAwaitingAsync(DateOnly today, CancellationToken ct)
    {
        // Employment contracts only (an onboarding agreement belongs to a candidate). The lapse rule lives on the entity, so Sent
        // contracts past their sign-by date are dropped through it instead of a second copy of the rule in SQL.
        var sent = await db.Contracts.AsNoTracking()
            .Where(contract => contract.Status == ContractStatus.Sent && contract.EmployeeId != null)
            .ToListAsync(ct);
        var open = sent.Where(contract => contract.EffectiveStatus(today) == ContractStatus.Sent)
            .OrderBy(contract => contract.SentAt).ThenBy(contract => contract.Id).ToList();
        var employeeIds = open.Select(contract => contract.EmployeeId!.Value).ToList();
        var names = await db.Employees.AsNoTracking().Where(employee => employeeIds.Contains(employee.Id))
            .ToDictionaryAsync(employee => employee.Id, employee => employee.FullName, ct);
        return TaskRows.Build(
            DashboardTaskKind.ContractsAwaitingSignature, overdue: false,
            [.. open.Select(contract => new TaskSubject(contract.Id, names.GetValueOrDefault(contract.EmployeeId!.Value) ?? "Unknown", contract.SentAt))]);
    }

    private async Task<DashboardTask?> HsOutstandingAsync(CancellationToken ct)
    {
        // A Pending row of an older version is superseded (computed on read, domain rule 4): it can no longer be acknowledged,
        // so it is not something the admin can chase and is left out. Counted and grouped in SQL: every active employee can be here.
        var rows =
            from acknowledgement in db.HsAcknowledgements.AsNoTracking()
            where acknowledgement.Status == HsAcknowledgementStatus.Pending
            join employee in db.Employees.AsNoTracking() on acknowledgement.EmployeeId equals employee.Id
            where employee.LifecycleStatus == LifecycleStatus.Active
            join document in db.HsDocuments.AsNoTracking() on acknowledgement.HsDocumentId equals document.Id
            where acknowledgement.DocumentVersion == document.CurrentVersion
            select new { EmployeeId = employee.Id, employee.FullName, acknowledgement.AssignedAt, DocumentId = document.Id, document.Title, acknowledgement.DocumentVersion };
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
}
