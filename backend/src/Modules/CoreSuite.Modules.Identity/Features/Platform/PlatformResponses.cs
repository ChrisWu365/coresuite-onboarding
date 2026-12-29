using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Tenants;

namespace CoreSuite.Modules.Identity.Features.Platform;

/// <summary>One company in the platform list. It holds nothing about the people employed there (AC-34.9).</summary>
/// <param name="Id">The company id.</param>
/// <param name="Name">The company name.</param>
/// <param name="Status">The company's status.</param>
/// <param name="HasAccess">False when the company is suspended or its last day has passed: its members are refused.</param>
/// <param name="ExpiresOn">The last day with access, a New Zealand calendar day; empty when access never ends.</param>
/// <param name="CreatedAt">When the company was created.</param>
/// <param name="ActiveMembers">How many people are members of the company now.</param>
/// <param name="Version">The row version. Send it back unchanged with every change so a second administrator's change is noticed.</param>
/// <param name="DeletionDueAt">When a leaving company is deleted; empty when it is not leaving or its deletion is on hold.</param>
/// <param name="DeletionOnHold">True when the deletion waits for the administrator after a restore of a backup.</param>
public sealed record TenantListItem(
    string Id,
    string Name,
    TenantStatus Status,
    bool HasAccess,
    DateOnly? ExpiresOn,
    DateTimeOffset CreatedAt,
    int ActiveMembers,
    uint Version,
    DateTimeOffset? DeletionDueAt,
    bool DeletionOnHold);

/// <summary>One company with what the platform administrator may do next.</summary>
/// <param name="Id">The company id.</param>
/// <param name="Name">The company name.</param>
/// <param name="Status">The company's status.</param>
/// <param name="HasAccess">False when the company is suspended or its last day has passed.</param>
/// <param name="ExpiresOn">The last day with access, a New Zealand calendar day; empty when access never ends.</param>
/// <param name="CreatedAt">When the company was created.</param>
/// <param name="ActiveMembers">How many people are members of the company now.</param>
/// <param name="Version">The row version; send it back unchanged with the next change.</param>
/// <param name="AllowedStatuses">The statuses the company may move to from its current one, from the state machine; any other is refused with 409.</param>
/// <param name="Owner">Whether the company has an Owner, and whether an Owner invitation is open.</param>
/// <param name="ReplyTo">The address replies to the company's emails go to; empty when none is set.</param>
/// <param name="Deletion">The waiting deletion; empty when the company is not leaving.</param>
/// <param name="CanBeDeleted">True when a deletion can be asked for: not the first company and not leaving.</param>
public sealed record TenantDetail(
    string Id,
    string Name,
    TenantStatus Status,
    bool HasAccess,
    DateOnly? ExpiresOn,
    DateTimeOffset CreatedAt,
    int ActiveMembers,
    uint Version,
    IReadOnlyList<TenantStatus> AllowedStatuses,
    OwnerState Owner,
    string? ReplyTo,
    TenantDeletionState? Deletion,
    bool CanBeDeleted);

/// <summary>The waiting deletion of a company.</summary>
/// <param name="RequestedAt">When it was asked for.</param>
/// <param name="DueAt">When the company is deleted, 90 days after the request. A deletion on hold is not deleted then.</param>
/// <param name="Reason">Why, from a fixed list.</param>
/// <param name="OnHold">True after a restore of a backup: the company is never deleted by itself; cancel, and ask again if it really leaves.</param>
public sealed record TenantDeletionState(DateTimeOffset RequestedAt, DateTimeOffset DueAt, TenantDeletionReason Reason, bool OnHold);

/// <summary>Where a company stands on its first Owner.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OwnerKind>))]
public enum OwnerKind
{
    /// <summary>No Owner and no open invitation: the administrator may invite one.</summary>
    None,

    /// <summary>An Owner invitation is open (it may have expired): the administrator may resend or revoke it.</summary>
    Pending,

    /// <summary>The company has an Owner; the platform can still invite a replacement Owner with a reason (an open replacement invitation is then in <c>email</c>, <c>expiresAt</c> and <c>expired</c>).</summary>
    HasOwner,
}

/// <summary>The Owner state of a company: whether it has an Owner and which Owner invitation is open.</summary>
/// <param name="Kind">Which of the three states it is.</param>
/// <param name="Email">The address of the open Owner invitation when there is one (<c>Pending</c>, or <c>HasOwner</c> with a replacement invited); empty otherwise.</param>
/// <param name="ExpiresAt">When the open invitation's link stops working; empty without an open invitation.</param>
/// <param name="Expired">True when the open invitation has expired. It can still be resent or revoked.</param>
public sealed record OwnerState(OwnerKind Kind, string? Email, DateTimeOffset? ExpiresAt, bool Expired);

/// <summary>One member of a company, as the platform administrator sees them. It holds nothing from the company's HR data.</summary>
/// <param name="UserId">The member's user id, used to reset their second sign-in step.</param>
/// <param name="Email">The member's sign-in email address.</param>
/// <param name="RoleName">The name of the member's role in this company.</param>
/// <param name="SystemRole">The system role when the member's role is one (<c>Owner</c>, ...); empty for a custom role.</param>
/// <param name="TwoFactorEnabled">True when the member has set up the second sign-in step; only then can it be reset.</param>
/// <param name="IsYou">True for the caller: an administrator cannot reset their own account here.</param>
public sealed record PlatformMember(Guid UserId, string Email, string RoleName, SystemRole? SystemRole, bool TwoFactorEnabled, bool IsYou);
