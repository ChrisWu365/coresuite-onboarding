using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;

namespace CoreSuite.Modules.Hr.Features.Employees.Import.RunImport;

/// <summary>
/// Adds what a plan says to the context, to be written by one save: through EF, because the personal fields are encrypted
/// by its interceptor (the recorded exception to set-based bulk writes; at most 500 people).
/// </summary>
internal static class ImportWriter
{
    /// <summary>Returns the names of the new sites.</summary>
    public static IReadOnlyList<string> AddImport(
        this HrDbContext db, ImportPlan plan, IEnumerable<Site> existing, string actor, DateTimeOffset now, DateOnly today)
    {
        var sites = existing.ToDictionary(site => site.Id);
        var created = plan.NewSites.ToDictionary(site => site.Key, site => new Site(site.Name, null), StringComparer.Ordinal);
        db.Sites.AddRange(created.Values);

        var clock = new AuditClock(now);
        foreach (var draft in plan.ToImport)
        {
            var row = draft.Values;
            var profile = new EmployeeProfile(
                row.DateOfBirth, row.Phone, row.Address, row.EmergencyContactName, row.EmergencyContactPhone,
                row.EmergencyContactRelationship, row.StartDate);
            var employee = Employee.Import(row.FullName!, row.Email!, row.PositionTitle!, profile, today);
            db.Employees.Add(employee);
            db.AddEmployeeTransition(
                employee, EmployeeAuditActions.Imported, Employee.InitialLifecycleStatus, actor, clock.Next(), Employee.ImportOverrideReason);

            if (SiteOf(draft, sites, created) is { } site)
            {
                db.EmployeeSites.Add(EmployeeSite.Create(employee.Id, site, null, row.SiteStartDate ?? today));
                db.AddEmployeeAction(employee, EmployeeAuditActions.SiteAssigned, actor, clock.Next(), site.Name);
            }
        }

        return [.. created.Values.Select(site => site.Name)];
    }

    // The existing site of the row or the new one; null for a row without a site.
    private static Site? SiteOf(ImportDraft draft, Dictionary<Guid, Site> existing, Dictionary<string, Site> created)
    {
        if (draft.SiteId is { } id)
        {
            return existing[id];
        }

        return draft.NewSiteKey is { } key ? created[key] : null;
    }
}
