using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Modules.Identity.Features.Me;

/// <summary>The signed-in administrator.</summary>
/// <param name="UserId">The user id (the token's <c>sub</c>).</param>
/// <param name="Email">The sign-in email address.</param>
/// <param name="Roles">The roles in the access token.</param>
/// <param name="Tenants">The tenants the user is a member of, sorted by name. Send the chosen id in the <c>X-Tenant-Id</c> header on every other admin request.</param>
public sealed record MeResponse(string UserId, string Email, IReadOnlyList<string> Roles, IReadOnlyList<TenantSummary> Tenants);

/// <summary>The one admin endpoint that works without a tenant: it is how the client finds out which tenants it may name.</summary>
[TenantAccess(TenantAccessMode.None)]
public sealed class MeController(ICurrentUser currentUser, GetMeHandler handler) : AdminControllerBase
{
    /// <summary>The signed-in administrator, as described by the access token, with the tenants they belong to.</summary>
    [HttpGet]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<MeResponse>> Get(CancellationToken cancellationToken) => await handler.HandleAsync(
        currentUser.UserId,
        User.FindFirst(Claims.Email)?.Value ?? string.Empty,
        [.. User.FindAll(Claims.Role).Select(claim => claim.Value)],
        cancellationToken);
}
