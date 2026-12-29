using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Features.Dashboard;

/// <summary>The dashboard in one read: the workforce row, the two task lists, the site allocation and the people without a site.</summary>
/// <param name="Workforce">The headline counts.</param>
/// <param name="Onboarding">Tasks about people joining, overdue first; zero counts are omitted.</param>
/// <param name="Compliance">Tasks about compliance and delivery, overdue first; zero counts are omitted.</param>
/// <param name="Sites">Active sites by headcount (highest first), then name.</param>
/// <param name="Unassigned">Active employees with no current site assignment.</param>
public sealed record DashboardOverviewResponse(
    WorkforceSummary Workforce,
    IReadOnlyList<DashboardTask> Onboarding,
    IReadOnlyList<DashboardTask> Compliance,
    IReadOnlyList<SiteAllocationItem> Sites,
    IReadOnlyList<UnassignedPerson> Unassigned);

/// <summary>The workforce counts. A count is <c>null</c> when the member may not read its area; the optional dates and name are <c>null</c> when there is nobody to describe or the area is not readable.</summary>
/// <param name="Active">Employees in <c>Active</c> status; <c>null</c> without <c>employees.read</c>.</param>
/// <param name="ActiveSites">Active sites; <c>null</c> without <c>sites.read</c>.</param>
/// <param name="Onboarding">Candidates still moving through onboarding; <c>null</c> without <c>candidates.read</c>.</param>
/// <param name="OnboardingFirstStart">Earliest start date among them.</param>
/// <param name="OnboardingLastStart">Latest start date among them.</param>
/// <param name="Offboarding">Employees being offboarded; <c>null</c> without <c>employees.read</c>.</param>
/// <param name="NextOffboardingName">Name of the employee leaving next.</param>
/// <param name="NextOffboardingDate">Last day of the employee leaving next.</param>
/// <param name="NotAssigned">Active employees with no current site assignment; <c>null</c> without <c>employees.read</c>.</param>
public sealed record WorkforceSummary(
    int? Active,
    int? ActiveSites,
    int? Onboarding,
    DateOnly? OnboardingFirstStart,
    DateOnly? OnboardingLastStart,
    int? Offboarding,
    string? NextOffboardingName,
    DateOnly? NextOffboardingDate,
    int? NotAssigned);

/// <summary>One task row: <c>Count</c> subjects need attention for <c>Kind</c>.</summary>
/// <param name="Kind">What needs attention.</param>
/// <param name="Overdue">Whether the task is past its time limit (listed first).</param>
/// <param name="Count">How many people or items are affected (always above zero). <c>ContractsAwaitingSignature</c> counts employees, not contracts.</param>
/// <param name="Names">Up to three names, oldest first; for the two visa tasks the earliest expiry first.</param>
/// <param name="SubjectId">The candidate or employee when <c>Count</c> is 1, for every kind except <c>EmailFailed</c>; otherwise <c>null</c>.</param>
/// <param name="Since">When the oldest item started waiting, when that is known; <c>null</c> for the two visa tasks.</param>
/// <param name="Detail">Short extra wording for the row, when the kind has any.</param>
public sealed record DashboardTask(
    DashboardTaskKind Kind,
    bool Overdue,
    int Count,
    IReadOnlyList<string> Names,
    Guid? SubjectId,
    DateTimeOffset? Since,
    string? Detail);

/// <summary>
/// The kinds of dashboard task. <c>VisaExpired</c> and <c>VisaExpiresSoon</c> are about workers who are <c>Active</c> or being
/// offboarded and need <c>sensitive_data.read</c>: the visa has expired, or it expires from today up to and including the 90th day
/// from today. <c>RightToWorkMissing</c> lists those workers without a recorded right to work.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DashboardTaskKind>))]
public enum DashboardTaskKind
{
    LinkExpired,
    ToReview,
    ReadyToActivate,
    VisaExpired,
    VisaExpiresSoon,
    EmailFailed,
    ContractsAwaitingSignature,
    HsOutstanding,
    HsMissing,
    LastDayPassed,
    RightToWorkMissing,
}

/// <summary>An active site with the number of active assignments held by <c>Active</c> employees.</summary>
public sealed record SiteAllocationItem(Guid SiteId, string SiteName, int Headcount);

/// <summary>An active employee with no current site assignment.</summary>
public sealed record UnassignedPerson(Guid Id, string FullName);

/// <summary>The numbers behind the sidebar badges.</summary>
/// <param name="CandidatesNeedingYou">Candidates whose <c>stage</c> is <c>NeedsYou</c>; <c>null</c> without <c>candidates.read</c>.</param>
/// <param name="FailedEmails">Emails that failed to send; <c>null</c> without <c>emails.read</c>.</param>
public sealed record AttentionCountsResponse(int? CandidatesNeedingYou, int? FailedEmails);

/// <summary>One audit row without personal data: no reason text and no status values.</summary>
/// <param name="OccurredAt">When the action happened.</param>
/// <param name="Actor">Who did it.</param>
/// <param name="Action">The audit action name.</param>
/// <param name="EntityType">The kind of record it touched.</param>
/// <param name="EntityId">The record it touched.</param>
/// <param name="SubjectName">The candidate, employee or site the row is about, or <c>null</c> when there is none.</param>
public sealed record ActivityItem(DateTimeOffset OccurredAt, string Actor, string Action, string EntityType, Guid EntityId, string? SubjectName);

/// <summary>Which steps of setting up the company are done: <c>true</c> means done, <c>false</c> open. A step is <c>null</c> when the member may not know it.</summary>
/// <param name="ContractTemplate">An active contract template exists; <c>null</c> unless the member holds <c>contract_templates.manage</c> or <c>candidates.manage</c>.</param>
/// <param name="MandatoryHsDocument">An active mandatory H&amp;S document exists; <c>null</c> unless the member holds <c>hs.manage</c> or <c>candidates.manage</c>.</param>
/// <param name="Site">An active site exists; <c>null</c> without <c>sites.manage</c>.</param>
/// <param name="FirstCandidate">The company has had a candidate, open or closed, or has an employee and the member holds <c>employees.read</c>; <c>null</c> without <c>candidates.manage</c>.</param>
public sealed record SetupStatusResponse(bool? ContractTemplate, bool? MandatoryHsDocument, bool? Site, bool? FirstCandidate);
