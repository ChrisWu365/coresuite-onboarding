using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Modules.Identity.Features.Me;

/// <summary>The signed-in user.</summary>
/// <param name="UserId">The user id (the token's <c>sub</c>).</param>
/// <param name="Email">The sign-in email address.</param>
/// <param name="Tenants">The tenants the user is a member of, sorted by name; empty when there are none. Send the chosen id in the <c>X-Tenant-Id</c> header on every other admin request.</param>
/// <param name="IsPlatformAdmin">True when the account holds the platform right: it may open the platform pages (<c>api/platform</c>), which show no company data.</param>
public sealed record MeResponse(string UserId, string Email, IReadOnlyList<MeTenant> Tenants, bool IsPlatformAdmin);

/// <summary>A tenant the user belongs to, with their role there.</summary>
/// <param name="Id">The tenant id, sent back in the <c>X-Tenant-Id</c> header.</param>
/// <param name="Name">The company name.</param>
/// <param name="Status">The tenant's status.</param>
/// <param name="HasAccess">False when the tenant is suspended or its expiry has passed.</param>
/// <param name="Role">The name of the user's role in this tenant.</param>
/// <param name="IsOwner">True when the role is <c>Owner</c>.</param>
/// <param name="Permissions">Every permission that counts for the user in this tenant: the role's, fewer when the user is limited to sites.</param>
/// <param name="DeletionDueAt">When a leaving company is deleted; empty when it is not leaving or its deletion is on hold.</param>
/// <param name="DeletionOnHold">True when the company is leaving and no day is set: its deletion is on hold.</param>
/// <param name="SiteLimited">True when the user sees only the people at their sites in this tenant.</param>
/// <param name="SiteCount">How many sites a limited user has; 0 means they see nobody. 0 without a limit.</param>
/// <param name="AccessVersion">Changes when what the user may see or do in this tenant changes. Every answer to a request in the tenant carries the current value in the <c>X-Access-Version</c> header; on a difference, read <c>me</c> again.</param>
public sealed record MeTenant(
    string Id, string Name, TenantStatus Status, bool HasAccess, string Role, bool IsOwner, IReadOnlyList<PermissionKey> Permissions,
    DateTimeOffset? DeletionDueAt, bool DeletionOnHold, bool SiteLimited, int SiteCount, string AccessVersion);

/// <summary>The one admin endpoint that works without a tenant: it is how the client finds out which tenants it may name and what the user may do in each.</summary>
[TenantAccess(TenantAccessMode.None)]
public sealed class MeController(ICurrentUser currentUser, GetMeHandler handler) : AdminControllerBase
{
    /// <summary>The signed-in user, as described by the access token, with the tenants they belong to and their role in each. Any signed-in user gets 200.</summary>
    [HttpGet]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<MeResponse>> Get(CancellationToken cancellationToken) => await handler.HandleAsync(
        currentUser.UserId,
        User.FindFirst(Claims.Email)?.Value ?? string.Empty,
        cancellationToken);
}
