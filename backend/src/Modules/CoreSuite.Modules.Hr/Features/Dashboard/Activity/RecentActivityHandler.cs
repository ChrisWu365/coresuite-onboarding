using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Activity;

/// <summary>The latest audit rows, only of the record kinds the member may read (AC-31.10): the others are left out of the query, so the feed still fills up to five.</summary>
public sealed class RecentActivityHandler(HrDbContext db, ICurrentMember member)
{
    public const int Limit = 5;

    // The area whose read permission shows the rows about a record kind.
    private static readonly IReadOnlyDictionary<string, PermissionKey> ReadOf = new Dictionary<string, PermissionKey>
    {
        [AuditLog.CandidateEntity] = PermissionKey.CandidatesRead,
        [AuditLog.EmployeeEntity] = PermissionKey.EmployeesRead,
        [AuditLog.ContractEntity] = PermissionKey.ContractsRead,
        [AuditLog.HsDocumentEntity] = PermissionKey.HsRead,
        [AuditLog.EmailTemplateEntity] = PermissionKey.EmailsRead,
        [AuditLog.ContractTemplateEntity] = PermissionKey.ContractTemplatesRead,
    };

    public async Task<IReadOnlyList<ActivityItem>> HandleAsync(CancellationToken ct)
    {
        var visible = ReadOf.Where(pair => member.Has(pair.Value)).Select(pair => pair.Key).ToArray();
        if (visible.Length == 0)
        {
            return [];
        }

        // Projected in SQL so the free-text reason and the statuses are never read (AC-06.16: no personal data). Wizard step
        // saves are left out: one candidate filling the form would push every real event off a five-row feed (AC-23.14).
        var rows = await db.AuditLogs.AsNoTracking()
            .Where(log => log.Action != CandidateAuditActions.StepSaved && visible.Contains(log.EntityType))
            .OrderByDescending(log => log.OccurredAt)
            .ThenByDescending(log => log.Id)
            .Take(Limit)
            .Select(log => new { log.OccurredAt, log.Actor, log.Action, log.EntityType, log.EntityId })
            .ToListAsync(ct);

        var names = new Dictionary<(string Type, Guid Id), string>();
        await AddNamesAsync(names, rows.Where(row => row.EntityType == AuditLog.CandidateEntity).Select(row => row.EntityId).ToList(), AuditLog.CandidateEntity,
            ids => db.Candidates.AsNoTracking().Where(candidate => ids.Contains(candidate.Id)).Select(candidate => new KeyValuePair<Guid, string>(candidate.Id, candidate.FullName)), ct);
        await AddNamesAsync(names, rows.Where(row => row.EntityType == AuditLog.EmployeeEntity).Select(row => row.EntityId).ToList(), AuditLog.EmployeeEntity,
            ids => db.Employees.AsNoTracking().Where(employee => ids.Contains(employee.Id)).Select(employee => new KeyValuePair<Guid, string>(employee.Id, employee.FullName)), ct);
        // A contract event is named after its employee, or after its candidate while an onboarding agreement has no employee
        // yet (AC-23.9); ck_contracts_has_owner guarantees one of the two joins matches. Other entity types stay unnamed.
        await AddNamesAsync(names, rows.Where(row => row.EntityType == AuditLog.ContractEntity).Select(row => row.EntityId).ToList(), AuditLog.ContractEntity,
            ids => from contract in db.Contracts.AsNoTracking()
                   where ids.Contains(contract.Id)
                   join employee in db.Employees on contract.EmployeeId equals (Guid?)employee.Id into employees
                   from employee in employees.DefaultIfEmpty()
                   join candidate in db.Candidates on contract.CandidateId equals (Guid?)candidate.Id into candidates
                   from candidate in candidates.DefaultIfEmpty()
                   select new KeyValuePair<Guid, string>(contract.Id, employee != null ? employee.FullName : candidate!.FullName), ct);

        return [.. rows.Select(row => new ActivityItem(
            row.OccurredAt, row.Actor, row.Action, row.EntityType, row.EntityId, names.GetValueOrDefault((row.EntityType, row.EntityId))))];
    }

    private static async Task AddNamesAsync(
        Dictionary<(string Type, Guid Id), string> names, List<Guid> ids, string type,
        Func<List<Guid>, IQueryable<KeyValuePair<Guid, string>>> query, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return;
        }

        foreach (var pair in await query(ids).ToListAsync(ct))
        {
            names[(type, pair.Key)] = pair.Value;
        }
    }
}
