using CoreSuite.Modules.Identity.Features.Roles.CreateRole;
using CoreSuite.Modules.Identity.Features.Roles.DeleteRole;
using CoreSuite.Modules.Identity.Features.Roles.ListRoles;
using CoreSuite.Modules.Identity.Features.Roles.UpdateRole;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Identity.Features.Roles;

/// <summary>
/// The roles of the current tenant. Every endpoint needs <c>roles.manage</c>; without it the answer is 403
/// <c>permission_denied</c>, without a signed-in user 401.
/// </summary>
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class RolesController : AdminControllerBase
{
    /// <summary>Lists the system and custom roles with their permissions and use, and every permission with its rules.</summary>
    [RequirePermission(PermissionKey.RolesManage)]
    [HttpGet]
    [ProducesResponseType<RolesResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RolesResponse>> List([FromServices] ListRolesHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>
    /// Creates a custom role; it can be given at once. 400 under <c>name</c> (empty, too long, control character) or
    /// <c>permissions</c> (none, unknown, or a needed one missing), 403 for a permission the caller does not hold, 409 under
    /// <c>name</c> when another role of the tenant has the name.
    /// </summary>
    [RequirePermission(PermissionKey.RolesManage)]
    [HttpPost]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoleResponse>> Create(
        CreateRoleRequest request, [FromServices] CreateRoleHandler handler, CancellationToken ct) =>
        ToCreatedResult(await handler.HandleAsync(request, ct));

    /// <summary>
    /// Changes a custom role; its members have the new permissions from their next request. 400 as for creating, 403 when the
    /// role or the request holds a permission the caller does not, 404 for an unknown role, 409 for a system role (reason
    /// <c>system_role</c>), under <c>version</c> when someone else changed the role (reload it), or under <c>name</c> when the
    /// name is taken.
    /// </summary>
    [RequirePermission(PermissionKey.RolesManage)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoleResponse>> Update(
        Guid id, UpdateRoleRequest request, [FromServices] UpdateRoleHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>
    /// Deletes a custom role; the history keeps its name. 403 when the role holds a permission the caller does not, 404 for an
    /// unknown role, 409 for a system role (reason <c>system_role</c>) or a role in use (reason <c>role_in_use</c> with
    /// <c>memberCount</c> and <c>pendingInvitationCount</c>).
    /// </summary>
    [RequirePermission(PermissionKey.RolesManage)]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(Guid id, [FromServices] DeleteRoleHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? NoContent() : ToProblem(result.Error);
    }
}
