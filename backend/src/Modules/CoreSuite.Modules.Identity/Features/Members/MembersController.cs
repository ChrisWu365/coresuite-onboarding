using CoreSuite.Modules.Identity.Features.Members.ChangeMemberRole;
using CoreSuite.Modules.Identity.Features.Members.InviteMember;
using CoreSuite.Modules.Identity.Features.Members.LeaveTenant;
using CoreSuite.Modules.Identity.Features.Members.ListMembers;
using CoreSuite.Modules.Identity.Features.Members.RemoveMember;
using CoreSuite.Modules.Identity.Features.Members.ResendInvitation;
using CoreSuite.Modules.Identity.Features.Members.RevokeInvitation;
using CoreSuite.Modules.Identity.Features.Members.SetMemberSites;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Identity.Features.Members;

/// <summary>The people who can work in the current tenant, and the invitations that bring more.</summary>
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class MembersController : AdminControllerBase
{
    /// <summary>Lists the active members, the open invitations and the roles, with whether the caller may give each role.</summary>
    [RequirePermission(PermissionKey.MembersRead)]
    [HttpGet]
    [ProducesResponseType<MembersResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MembersResponse>> List([FromServices] ListMembersHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>
    /// Invites a person by email. The invitation lasts 7 days and the link is sent only to that address; it is never returned.
    /// 409 when the address is already a member or has an open invitation, 403 for a role the caller may not give, 400 for a role
    /// of another tenant, 502 (nothing saved) when the email cannot be sent.
    /// </summary>
    [RequirePermission(PermissionKey.MembersInvite)]
    [HttpPost("invitations")]
    [ProducesResponseType<InvitationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<InvitationResponse>> Invite(
        InviteMemberRequest request, [FromServices] InviteMemberHandler handler, CancellationToken ct) =>
        ToCreatedResult(await handler.HandleAsync(request, ct));

    /// <summary>Replaces the invitation's link and starts 7 new days; the earlier link stops working. 409 when it was accepted or revoked, 502 (earlier link kept) when the email cannot be sent.</summary>
    [RequirePermission(PermissionKey.MembersInvite)]
    [HttpPost("invitations/{id:guid}/resend")]
    [ProducesResponseType<InvitationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<InvitationResponse>> Resend(
        Guid id, [FromServices] ResendInvitationHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Ends the invitation's link. 409 when it was accepted or revoked already.</summary>
    [RequirePermission(PermissionKey.MembersInvite)]
    [HttpPost("invitations/{id:guid}/revoke")]
    [ProducesResponseType<InvitationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvitationResponse>> Revoke(
        Guid id, [FromServices] RevokeInvitationHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Gives a member another role; it applies to their next request. 403 for a role above the caller's or an Owner change by a non-Owner, 409 <c>last_owner</c> when it would leave no Owner.</summary>
    [RequirePermission(PermissionKey.MembersManage)]
    [HttpPut("{userId:guid}/role")]
    [ProducesResponseType<MemberResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MemberResponse>> ChangeRole(
        Guid userId, ChangeMemberRoleRequest request, [FromServices] ChangeMemberRoleHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(userId, request, ct));

    /// <summary>
    /// Limits a member to some sites or removes the limit; it applies to their next request. 400 under <c>siteIds</c> for more than
    /// 100 sites, sites without a limit or an unknown site, 403 for a member above the caller, 409 for an <c>Owner</c> or the caller.
    /// </summary>
    [RequirePermission(PermissionKey.MembersManage)]
    [HttpPut("{userId:guid}/sites")]
    [ProducesResponseType<MemberResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MemberResponse>> SetSites(
        Guid userId, SetMemberSitesRequest request, [FromServices] SetMemberSitesHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(userId, request, ct));

    /// <summary>Removes a member's access to this tenant (their account and other tenants stay). The caller's own id leaves the company. 403 for removing an Owner as a non-Owner, 409 <c>last_owner</c> for the last Owner.</summary>
    [RequirePermission(PermissionKey.MembersManage)]
    [HttpDelete("{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Remove(Guid userId, [FromServices] RemoveMemberHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(userId, ct);
        return result.IsSuccess ? NoContent() : ToProblem(result.Error);
    }

    /// <summary>The caller leaves the current tenant. Any member may; 409 <c>last_owner</c> for the last Owner.</summary>
    [AnyMember]
    [OpenToSiteLimited]
    [HttpPost("leave")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Leave([FromServices] LeaveTenantHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(ct);
        return result.IsSuccess ? NoContent() : ToProblem(result.Error);
    }
}
