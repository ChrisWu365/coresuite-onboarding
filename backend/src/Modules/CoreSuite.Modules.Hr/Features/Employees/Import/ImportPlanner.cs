using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr.Features.Employees.UpdateEmployee;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// Works out what importing a sheet would do today: field rules, then the known people, then the sites. The number of
/// statements it reads with does not depend on the number of rows (AC-54.31). Only the import asks for the sites to be locked
/// (<c>forUse</c>): a preview saves nothing.
/// </summary>
public sealed class ImportPlanner(HrDbContext db, IFieldProtector protector, IValidator<UpdateEmployeeRequest> form)
{
    internal async Task<ImportPlan> BuildAsync(ImportSheet sheet, DateOnly today, bool forUse, CancellationToken ct)
    {
        var rows = sheet.Rows.Select(row => ImportRowRules.Check(row, form, today)).ToList();
        await ImportPeople.ApplyAsync(db, protector, rows, ct);
        await ImportSites.ApplyAsync(db, rows, forUse, ct);
        return new ImportPlan(rows, sheet.IgnoredColumns);
    }
}
