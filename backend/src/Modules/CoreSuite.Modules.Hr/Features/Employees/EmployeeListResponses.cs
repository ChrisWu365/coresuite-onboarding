using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Employees;

namespace CoreSuite.Modules.Hr.Features.Employees;

/// <summary>The order of the employee list.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmployeeSort>))]
public enum EmployeeSort
{
    /// <summary>Newest first (the default).</summary>
    Newest,

    /// <summary>By name, ignoring case.</summary>
    Name,

    /// <summary>Latest start date first; employees without one come last.</summary>
    StartDate,
}

/// <summary>One page of the employee list.</summary>
/// <param name="Items">The employees of this page; empty for a page past the end.</param>
/// <param name="TotalCount">Employees that match every filter and the search, on all pages.</param>
/// <param name="Page">The page asked for, from 1.</param>
/// <param name="PageSize">The most employees a page holds.</param>
/// <param name="Counts">How many each tab would list.</param>
public sealed record EmployeePage(IReadOnlyList<EmployeeSummary> Items, int TotalCount, int Page, int PageSize, EmployeeCounts Counts);

/// <summary>
/// The number of employees per tab under the same search, <c>siteId</c>, <c>withoutSite</c> and <c>task</c>;
/// <c>lifecycleStatus</c>, <c>currentOnly</c> and <c>page</c> do not change them.
/// </summary>
/// <param name="Current">Everyone who is not <c>Inactive</c>.</param>
/// <param name="OnboardingInProgress">Employees in <c>OnboardingInProgress</c>.</param>
/// <param name="Active">Employees in <c>Active</c>.</param>
/// <param name="OffboardingInProgress">Employees in <c>OffboardingInProgress</c>.</param>
/// <param name="Inactive">Employees in <c>Inactive</c>.</param>
public sealed record EmployeeCounts(int Current, int OnboardingInProgress, int Active, int OffboardingInProgress, int Inactive);

/// <summary>An employee who can be chosen in a dialog.</summary>
/// <param name="Id">The employee.</param>
/// <param name="FullName">Full name.</param>
/// <param name="PositionTitle">Position.</param>
/// <param name="LifecycleStatus">Lifecycle status; never <c>Inactive</c>.</param>
public sealed record EmployeeChoice(Guid Id, string FullName, string PositionTitle, LifecycleStatus LifecycleStatus);
