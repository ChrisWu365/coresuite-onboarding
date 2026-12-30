using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Sites;

/// <summary>
/// Locks a site row until the caller's transaction ends, so assigning an employee to a site and deactivating the
/// site run one after the other: whichever comes second sees what the first did. Without it an assignment could be
/// added to a site while it is being deactivated and stay active on an inactive site. Call inside a transaction.
/// </summary>
internal static class SiteLocks
{
    /// <summary>Exclusive (<c>FOR UPDATE</c>): the site is about to change. Waits for every shared holder.</summary>
    public static async Task<Site?> LockSiteForChangeAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.Sites.FromSql($"SELECT * FROM hr.sites WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// Shared (<c>FOR SHARE</c>): the site must not change while the caller relies on it. Assignments to one site do
    /// not wait for each other, only for a deactivation.
    /// </summary>
    public static async Task<Site?> LockSiteForUseAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        (await db.Sites.FromSql($"SELECT * FROM hr.sites WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR SHARE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// The sites each name means, for the import: names match ignoring case and extra spaces, also spaces inside a stored name.
    /// A name without a site comes back once, with no site. The one statement holds the one definition of "the same name"
    /// (the lookup and the key that groups new sites). It locks nothing, so the preview waits for nobody.
    /// </summary>
    public static Task<List<SiteNameMatch>> FindSitesByNameAsync(this HrDbContext db, string[] names, CancellationToken ct) =>
        db.Database.SqlQuery<SiteNameMatch>($"""
            WITH input AS (
                SELECT n.name, lower(regexp_replace(btrim(n.name), '\s+', ' ', 'g')) AS key FROM unnest({names}) AS n(name)),
            matched AS MATERIALIZED (
                SELECT id, name, is_active, lower(regexp_replace(btrim(name), '\s+', ' ', 'g')) AS key FROM hr.sites
                WHERE tenant_id = {db.RequiredTenantId()}
                  AND lower(regexp_replace(btrim(name), '\s+', ' ', 'g')) IN (SELECT key FROM input))
            SELECT i.name AS "Input", i.key AS "Key", s.id AS "SiteId", s.is_active AS "IsActive", lower(s.name) = lower(i.name) AS "Exact"
            FROM input AS i LEFT JOIN matched AS s ON s.key = i.key
            """).ToListAsync(ct);

    /// <summary>
    /// The same lookup for the import itself: the sites found are locked <c>FOR SHARE</c> and then read again, so a deactivation
    /// or rename of one of them is waited for and seen. It reads again until every site it returns is locked, also one that got
    /// its name between two reads. Call inside a transaction.
    /// </summary>
    public static async Task<List<SiteNameMatch>> FindSitesByNameForUseAsync(this HrDbContext db, string[] names, CancellationToken ct)
    {
        HashSet<Guid> locked = [];
        var found = await db.FindSitesByNameAsync(names, ct);
        while (found.Select(match => match.SiteId).OfType<Guid>().Where(id => !locked.Contains(id)).Distinct().ToArray() is { Length: > 0 } unlocked)
        {
            await db.LockSitesForUseAsync(unlocked, ct);
            locked.UnionWith(unlocked);
            found = await db.FindSitesByNameAsync(names, ct);
        }

        return found;
    }

    /// <summary>
    /// One assignment of one employee, locked so a site deactivation that ends it at the same moment is seen: the row
    /// returned after waiting is the committed one, already ended, instead of a stale read that would be overwritten.
    /// </summary>
    public static async Task<EmployeeSite?> LockAssignmentAsync(this HrDbContext db, Guid id, Guid employeeId, CancellationToken ct) =>
        (await db.EmployeeSites.FromSql($"SELECT * FROM hr.employee_sites WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} AND employee_id = {employeeId} FOR UPDATE").ToListAsync(ct))
            .SingleOrDefault();

    /// <summary>The site's active assignments, locked so a concurrent end of one of them is not overwritten.</summary>
    public static async Task<List<EmployeeSite>> LockActiveAssignmentsAsync(this HrDbContext db, Guid siteId, CancellationToken ct) =>
        // A row ended meanwhile no longer matches once the lock is granted, so it is skipped rather than ended twice.
        await db.EmployeeSites.FromSql($"SELECT * FROM hr.employee_sites WHERE tenant_id = {db.RequiredTenantId()} AND site_id = {siteId} AND is_active ORDER BY id FOR UPDATE").ToListAsync(ct);

    /// <summary>
    /// The open rows (<c>is_active</c>) of one employee at one site, locked before the "already assigned" check: a scheduled end that
    /// has passed is closed first so the unique index on open rows does not refuse the new assignment, and a concurrent end of the
    /// same row is waited for instead of overwritten.
    /// </summary>
    public static async Task<List<EmployeeSite>> LockOpenAssignmentsAtSiteAsync(this HrDbContext db, Guid employeeId, Guid siteId, CancellationToken ct) =>
        await db.EmployeeSites.FromSql(
            $"SELECT * FROM hr.employee_sites WHERE tenant_id = {db.RequiredTenantId()} AND employee_id = {employeeId} AND site_id = {siteId} AND is_active ORDER BY id FOR UPDATE")
            .ToListAsync(ct);

    /// <summary>The open rows of several employees at one site, in id order; see <see cref="LockOpenAssignmentsAtSiteAsync"/>.</summary>
    public static async Task<List<EmployeeSite>> LockOpenAssignmentsOfEmployeesAtSiteAsync(
        this HrDbContext db, Guid[] employeeIds, Guid siteId, CancellationToken ct) =>
        await db.EmployeeSites.FromSql(
            $"SELECT * FROM hr.employee_sites WHERE tenant_id = {db.RequiredTenantId()} AND employee_id = ANY({employeeIds}) AND site_id = {siteId} AND is_active ORDER BY id FOR UPDATE")
            .ToListAsync(ct);

    /// <summary>
    /// Shared (<c>FOR SHARE</c>) in id order for several sites at once: an employee's offboarding must not run through a site
    /// that is being deactivated at the same moment. Shares do not wait for each other; the fixed order keeps callers from deadlocking.
    /// </summary>
    public static async Task LockSitesForUseAsync(this HrDbContext db, Guid[] ids, CancellationToken ct) =>
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.sites WHERE tenant_id = {db.RequiredTenantId()} AND id = ANY({ids}) ORDER BY id FOR SHARE", ct);

    /// <summary>
    /// The employee's active assignments in id order, locked so a site deactivation ending one of them at the same moment is
    /// not overwritten: a row ended meanwhile no longer matches once the lock is granted, so it is not ended twice.
    /// </summary>
    public static async Task<List<EmployeeSite>> LockActiveAssignmentsOfEmployeeAsync(this HrDbContext db, Guid employeeId, CancellationToken ct) =>
        await db.EmployeeSites.FromSql($"SELECT * FROM hr.employee_sites WHERE tenant_id = {db.RequiredTenantId()} AND employee_id = {employeeId} AND is_active ORDER BY id FOR UPDATE")
            .ToListAsync(ct);
}

/// <summary>One name of an import with one site it may mean; <c>SiteId</c> is null when no site has it.</summary>
internal sealed record SiteNameMatch(string Input, string Key, Guid? SiteId, bool? IsActive, bool? Exact);
