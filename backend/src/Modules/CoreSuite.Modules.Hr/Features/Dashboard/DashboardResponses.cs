using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.Dashboard;

/// <summary>Candidates waiting for an admin decision: <c>Count</c> equals the number of <c>Items</c>.</summary>
public sealed record ReviewQueueResponse(int Count, IReadOnlyList<ReviewQueueItem> Items);

/// <summary>One candidate in the review queue; <c>Status</c> is always <c>PendingReview</c>.</summary>
public sealed record ReviewQueueItem(Guid Id, string FullName, CandidateStatus Status);

/// <summary>Candidates waiting for activation: <c>Count</c> equals the number of <c>Items</c>.</summary>
public sealed record ActivationQueueResponse(int Count, IReadOnlyList<ActivationQueueItem> Items);

/// <summary>One candidate in the activation queue; <c>InductionSignedAt</c> is when they signed the H&amp;S acknowledgement, or <c>null</c> when there is no signature on record.</summary>
public sealed record ActivationQueueItem(Guid Id, string FullName, DateTimeOffset? InductionSignedAt);

/// <summary>An active site with the number of active assignments held by <c>Active</c> employees.</summary>
public sealed record SiteHeadcountItem(Guid SiteId, string SiteName, int Headcount);

/// <summary>One audit row without personal data: no reason text and no status values.</summary>
public sealed record ActivityItem(DateTimeOffset OccurredAt, string Actor, string Action, string EntityType, Guid EntityId);
