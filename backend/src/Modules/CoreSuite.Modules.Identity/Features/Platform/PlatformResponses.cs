using System.Text.Json.Serialization;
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
public sealed record TenantListItem(
    string Id,
    string Name,
    TenantStatus Status,
    bool HasAccess,
    DateOnly? ExpiresOn,
    DateTimeOffset CreatedAt,
    int ActiveMembers,
    uint Version);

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
/// <param name="Owner">Whether the company has an Owner, and if not whether one is invited.</param>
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
    OwnerState Owner);

/// <summary>Where a company stands on its first Owner.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OwnerKind>))]
public enum OwnerKind
{
    /// <summary>No Owner and no open invitation: the administrator may invite one.</summary>
    None,

    /// <summary>An Owner invitation is open (it may have expired): the administrator may resend or revoke it.</summary>
    Pending,

    /// <summary>The company has an Owner; the platform can no longer invite, resend or revoke.</summary>
    HasOwner,
}

/// <summary>The first-Owner state of a company.</summary>
/// <param name="Kind">Which of the three states it is.</param>
/// <param name="Email">The invited address when <c>kind</c> is <c>Pending</c>; empty otherwise.</param>
/// <param name="ExpiresAt">When the open invitation's link stops working; empty unless <c>Pending</c>.</param>
/// <param name="Expired">True when the open invitation has expired. It can still be resent or revoked.</param>
public sealed record OwnerState(OwnerKind Kind, string? Email, DateTimeOffset? ExpiresAt, bool Expired);
