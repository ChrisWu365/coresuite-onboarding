using CoreSuite.Modules.Identity.Features.Platform.CancelTenantDeletion;
using CoreSuite.Modules.Identity.Features.Platform.ChangeTenantExpiry;
using CoreSuite.Modules.Identity.Features.Platform.ChangeTenantReplyTo;
using CoreSuite.Modules.Identity.Features.Platform.ChangeTenantStatus;
using CoreSuite.Modules.Identity.Features.Platform.CreateTenant;
using CoreSuite.Modules.Identity.Features.Platform.GetTenant;
using CoreSuite.Modules.Identity.Features.Platform.InviteOwner;
using CoreSuite.Modules.Identity.Features.Platform.ListTenantMembers;
using CoreSuite.Modules.Identity.Features.Platform.ListTenants;
using CoreSuite.Modules.Identity.Features.Platform.RenameTenant;
using CoreSuite.Modules.Identity.Features.Platform.ResendOwnerInvitation;
using CoreSuite.Modules.Identity.Features.Platform.ResetMemberTwoFactor;
using CoreSuite.Modules.Identity.Features.Platform.RevokeOwnerInvitation;
using CoreSuite.Modules.Identity.Features.Platform.ScheduleTenantDeletion;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Identity.Features.Platform;

/// <summary>
/// The companies of this installation, for the platform administrator only. Every change carries the company's <c>version</c>:
/// 409 <c>tenant_stale</c> when another administrator changed it first. Nothing here shows a company's HR data.
/// </summary>
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class TenantsController : PlatformControllerBase
{
    /// <summary>Lists every company, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TenantListItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TenantListItem>>> List([FromServices] ListTenantsHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>Creates a company with its system roles and predefined email templates. 400 for an empty or used name (ignoring case), a start status other than Trial or Active, or a last day in the past.</summary>
    [HttpPost]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TenantDetail>> Create(CreateTenantRequest request, [FromServices] CreateTenantHandler handler, CancellationToken ct) =>
        ToCreatedResult(await handler.HandleAsync(request, ct));

    /// <summary>One company with the status changes allowed now and its first-Owner state.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TenantDetail>> Get(string id, [FromServices] GetTenantHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Renames the company. 400 for an empty or used name (ignoring case), 409 <c>tenant_stale</c> for an old version.</summary>
    [HttpPut("{id}/name")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantDetail>> Rename(string id, RenameTenantRequest request, [FromServices] RenameTenantHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>
    /// Moves the company to another status through its state machine; the change applies to the next request, portal links and emails included.
    /// 400 for a missing reason when suspending, 409 for a status not in <c>allowedStatuses</c> or <c>tenant_stale</c>.
    /// </summary>
    [HttpPost("{id}/status")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantDetail>> ChangeStatus(string id, ChangeTenantStatusRequest request, [FromServices] ChangeTenantStatusHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>Sets, changes or clears the last day with access; it applies at once. 400 for a day before today in New Zealand, 409 <c>tenant_stale</c> for an old version.</summary>
    [HttpPut("{id}/expiry")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantDetail>> ChangeExpiry(string id, ChangeTenantExpiryRequest request, [FromServices] ChangeTenantExpiryHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>
    /// Invites an Owner by email; the link goes only to that address and is never returned. While the company has Owners this is a replacement:
    /// 400 without a <c>reason</c> (kept in the history), and every current Owner is told by email. 409 when the company is suspended or expired,
    /// the address is already a member or an Owner invitation is already open (resend it), 502 (nothing saved) when the email cannot be sent.
    /// </summary>
    [HttpPost("{id}/owner-invitation")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<TenantDetail>> InviteOwner(string id, InviteOwnerRequest request, [FromServices] InviteOwnerHandler handler, CancellationToken ct) =>
        ToCreatedResult(await handler.HandleAsync(id, request, ct));

    /// <summary>Replaces the open Owner invitation's link and starts 7 new days. 404 without an open one, 502 (earlier link kept) when the email cannot be sent.</summary>
    [HttpPost("{id}/owner-invitation/resend")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<TenantDetail>> ResendOwnerInvitation(string id, [FromServices] ResendOwnerInvitationHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Ends the open Owner invitation's link. 404 without an open one.</summary>
    [HttpDelete("{id}/owner-invitation")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantDetail>> RevokeOwnerInvitation(string id, [FromServices] RevokeOwnerInvitationHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>The company's members: email, role and whether they have a second sign-in step. Nothing from the company's HR data.</summary>
    [HttpGet("{id}/members")]
    [ProducesResponseType<IReadOnlyList<PlatformMember>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<PlatformMember>>> ListMembers(string id, [FromServices] ListTenantMembersHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>
    /// Resets a member's second sign-in step: their sessions end, they are told by email and set it up again at the next sign-in. The account is global, so
    /// it applies in every company they belong to. 400 without a <c>reason</c>, 404 for a user who is not a member of this company, 409 <c>reset_own_account</c>
    /// for the caller's own account, 409 <c>two_factor_not_set_up</c> when there is nothing to reset.
    /// </summary>
    [HttpPost("{id}/members/{userId:guid}/two-factor-reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> ResetTwoFactor(string id, Guid userId, ResetMemberTwoFactorRequest request, [FromServices] ResetMemberTwoFactorHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, userId, request, ct);
        return result.IsSuccess ? NoContent() : ToProblem(result.Error);
    }

    /// <summary>Sets or clears the address replies to the company's emails go to. 400 for an invalid address, 409 <c>tenant_stale</c> for an old version.</summary>
    [HttpPut("{id}/reply-to")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantDetail>> ChangeReplyTo(string id, ChangeTenantReplyToRequest request, [FromServices] ChangeTenantReplyToHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>
    /// Asks for the deletion of the company: it is closed at once (status <c>Leaving</c>) and deleted 90 days later. 400 under <c>companyName</c>
    /// for a name that does not match (the code is not used up), under <c>code</c> for a wrong or used code; 409 <c>tenant_stale</c>,
    /// <c>tenant_leaving</c>, <c>first_company</c> or <c>account_locked</c>.
    /// </summary>
    [HttpPost("{id}/deletion")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantDetail>> ScheduleDeletion(string id, ScheduleTenantDeletionRequest request, [FromServices] ScheduleTenantDeletionHandler handler, CancellationToken ct) =>
        ToCreatedResult(await handler.HandleAsync(id, request, ct));

    /// <summary>Cancels the waiting deletion: the company gets the status it had. 404 once it is deleted, 409 <c>tenant_stale</c> or <c>not_leaving</c>.</summary>
    [HttpPost("{id}/deletion/cancel")]
    [ProducesResponseType<TenantDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantDetail>> CancelDeletion(string id, CancelTenantDeletionRequest request, [FromServices] CancelTenantDeletionHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));
}
