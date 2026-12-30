using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;

namespace CoreSuite.Modules.Hr.Features.Search;

/// <summary>
/// What the global search found (slice 59). A group is null when the member lacks the area's read permission: nothing was
/// read for it.
/// </summary>
public sealed record SearchResponse(
    SearchGroup<EmployeeHit>? Employees,
    SearchGroup<CandidateHit>? Candidates,
    SearchGroup<SiteHit>? Sites,
    SearchGroup<DocumentHit>? HsDocuments,
    SearchGroup<DocumentHit>? ContractTemplates);

/// <summary>The first results of one area and how many records match there.</summary>
/// <param name="Items">At most 5 results, the best first.</param>
/// <param name="Current">The matches that are current: not former, finished or inactive.</param>
/// <param name="Past">The matches that are former employees, finished candidates, or inactive sites or documents.</param>
public sealed record SearchGroup<T>(IReadOnlyList<T> Items, int Current, int Past);

public sealed record EmployeeHit(Guid Id, string FullName, string PositionTitle, LifecycleStatus LifecycleStatus);

public sealed record CandidateHit(Guid Id, string FullName, string PositionTitle, CandidateStatus Status);

public sealed record SiteHit(Guid Id, string Name, string Address, bool IsActive);

public sealed record DocumentHit(Guid Id, string Title, bool IsActive);
