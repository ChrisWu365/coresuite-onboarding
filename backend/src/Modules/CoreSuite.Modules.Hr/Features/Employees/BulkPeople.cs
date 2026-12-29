using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees;

/// <summary>The plain columns a bulk action decides by; nothing of it is encrypted.</summary>
public sealed record BulkPersonFacts(Guid Id, string FullName, LifecycleStatus Status, DateOnly? StartDate);

/// <summary>What the bulk actions share: who the sent ids mean, and the answer about them.</summary>
internal static class BulkPeople
{
    /// <summary>The employees of this company among <paramref name="ids"/>, by name.</summary>
    public static Task<List<BulkPersonFacts>> ReadBulkPeopleAsync(this HrDbContext db, Guid[] ids, CancellationToken ct) =>
        db.Employees.AsNoTracking().Where(employee => ids.Contains(employee.Id))
            .OrderBy(employee => EF.Functions.Collate(employee.FullName, ListSearch.NameCollation)).ThenBy(employee => employee.Id)
            .Select(employee => new BulkPersonFacts(employee.Id, employee.FullName, employee.LifecycleStatus, employee.StartDate))
            .ToListAsync(ct);

    /// <summary>One line per sent id: the people found by name, then the unknown ids, without a name.</summary>
    public static BulkResult Answer(Guid[] asked, List<BulkPersonFacts> found, Func<BulkPersonFacts?, Guid, BulkOutcome> decide, int emailCount)
    {
        var known = found.Select(person => person.Id).ToHashSet();
        List<BulkPerson> people =
        [
            .. found.Select(person => new BulkPerson(person.Id, person.FullName, decide(person, person.Id))),
            .. asked.Where(id => !known.Contains(id)).Select(id => new BulkPerson(id, null, decide(null, id))),
        ];
        return new BulkResult(people.Count(person => person.Outcome == BulkOutcome.Done), emailCount, people);
    }

    public static Guid[] DoneIds(this BulkResult result) =>
        [.. result.People.Where(person => person.Outcome == BulkOutcome.Done).Select(person => person.EmployeeId)];
}
