using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;

namespace CoreSuite.Modules.Hr.Features.Dashboard;

/// <summary>Candidates waiting for an admin decision: <c>Count</c> equals the number of <c>Items</c>.</summary>
public sealed record ReviewQueueResponse(int Count, IReadOnlyList<ReviewQueueItem> Items);

/// <summary>One candidate in the review queue; <c>Status</c> is <c>Submitted</c> or <c>PendingReview</c>.</summary>
public sealed record ReviewQueueItem(Guid Id, string FullName, CandidateStatus Status);

/// <summary>
/// One employee still onboarding. <c>ReadyToActivate</c> is true when activation would need no override;
/// <c>HsPendingCount</c> counts the pending acknowledgements of current mandatory H&amp;S documents.
/// </summary>
public sealed record OnboardingItem(
    Guid Id,
    string FullName,
    ContractStatus? LatestContractStatus,
    int HsPendingCount,
    int ActiveSiteCount,
    bool ReadyToActivate);

/// <summary>An active site with the number of active assignments held by <c>Active</c> employees.</summary>
public sealed record SiteHeadcountItem(Guid SiteId, string SiteName, int Headcount);

/// <summary>One audit row without personal data: no reason text and no status values.</summary>
public sealed record ActivityItem(DateTimeOffset OccurredAt, string Actor, string Action, string EntityType, Guid EntityId);
