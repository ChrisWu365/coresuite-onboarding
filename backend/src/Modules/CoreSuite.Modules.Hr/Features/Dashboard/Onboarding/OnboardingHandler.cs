using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Onboarding;

public sealed class OnboardingHandler(HrDbContext db)
{
    public async Task<IReadOnlyList<OnboardingItem>> HandleAsync(CancellationToken ct)
    {
        // By name, then id, so the order is stable. Four set-based queries however many employees are onboarding.
        var employees = await db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus == LifecycleStatus.OnboardingInProgress)
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.Id)
            .Select(employee => new { employee.Id, employee.FullName })
            .ToListAsync(ct);
        var ids = employees.ConvertAll(employee => employee.Id);

        var contracts = (await db.Contracts.AsNoTracking()
            .Where(contract => ids.Contains(contract.EmployeeId!.Value))
            .Select(contract => new { EmployeeId = contract.EmployeeId!.Value, contract.Status, contract.CreatedAt, contract.Id })
            .ToListAsync(ct)).ToLookup(contract => contract.EmployeeId);

        // The same rows the activation handler evaluates: current version of an active mandatory document (AC-06.5).
        var acks = (await db.HsAcknowledgements.AsNoTracking()
            .Where(ack => ids.Contains(ack.EmployeeId))
            .Join(db.HsDocuments, ack => ack.HsDocumentId, document => document.Id, (ack, document) => new { ack, document })
            .Where(row => row.document.IsMandatory && row.document.IsActive && row.ack.DocumentVersion == row.document.CurrentVersion)
            .Select(row => new { row.ack.EmployeeId, row.ack.Status })
            .ToListAsync(ct)).ToLookup(ack => ack.EmployeeId, ack => ack.Status);

        var siteCounts = await db.EmployeeSites.AsNoTracking()
            .Where(assignment => assignment.IsActive && ids.Contains(assignment.EmployeeId))
            .GroupBy(assignment => assignment.EmployeeId)
            .Select(group => new { EmployeeId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.EmployeeId, row => row.Count, ct);

        return [.. employees.Select(employee =>
        {
            var employeeContracts = contracts[employee.Id].ToList();
            var ackStatuses = acks[employee.Id].ToList();
            var latest = employeeContracts.OrderByDescending(contract => contract.CreatedAt).ThenByDescending(contract => contract.Id)
                .Select(contract => (ContractStatus?)contract.Status).FirstOrDefault();
            return new OnboardingItem(
                employee.Id,
                employee.FullName,
                latest,
                ackStatuses.Count(status => status == HsAcknowledgementStatus.Pending),
                siteCounts.GetValueOrDefault(employee.Id),
                ActivationReadiness.Evaluate(employeeContracts.Select(contract => contract.Status), ackStatuses).Count == 0);
        })];
    }
}
