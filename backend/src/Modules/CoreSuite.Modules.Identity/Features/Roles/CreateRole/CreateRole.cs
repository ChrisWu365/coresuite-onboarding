using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Identity.Features.Roles.CreateRole;

/// <summary>Create a custom role.</summary>
/// <param name="Name">At most 50 characters, without control characters, not used by another role of the tenant (ignoring case).</param>
/// <param name="Permissions">Permission names such as <c>pay.read</c>, at least one. Included permissions are added by the server.</param>
public sealed record CreateRoleRequest(string Name, IReadOnlyList<string> Permissions);

public sealed class CreateRoleValidator : AbstractValidator<CreateRoleRequest>
{
    public CreateRoleValidator()
    {
        RuleFor(request => request.Name).RoleName();
        RuleFor(request => request.Permissions).RolePermissionNames();
    }
}

/// <summary>Check the caller and the permissions → check the name → role and history in one save.</summary>
public sealed class CreateRoleHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<Result<RoleResponse>> HandleAsync(CreateRoleRequest request, CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var actor = Guid.Parse(currentUser.RequireUserId());

        // Read now, not from the request's start: a member demoted a moment ago no longer creates roles.
        var caller = await db.RoleOfAsync(tenantId, actor, ct);
        if (caller is null || !caller.Permissions.Contains(PermissionKey.RolesManage))
        {
            return Result.Failure<RoleResponse>(RolesErrors.NotAllowed);
        }

        var permissions = RoleChangeRules.Requested(caller, request.Permissions);
        if (permissions.IsFailure)
        {
            return Result.Failure<RoleResponse>(permissions.Error);
        }

        var role = TenantRole.CreateCustom(tenantId, request.Name, permissions.Value);
        if (await db.RoleNameTakenAsync(tenantId, role.Name, role.Id, ct))
        {
            return Result.Failure<RoleResponse>(RolesErrors.NameTaken);
        }

        db.TenantRoles.Add(role);
        db.Record(actor, tenantId, AuditAction.RoleCreated, role.Id, time.GetUtcNow(), RoleHistory.Created(role.Name, role.Permissions));
        return await db.SaveUnlessNameTakenAsync(ct)
            ? Result.Success(RolesData.ToResponse(role, 0, 0, caller.Permissions))
            : Result.Failure<RoleResponse>(RolesErrors.NameTaken);
    }
}
