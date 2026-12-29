using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Identity.Features.Roles.UpdateRole;

/// <summary>Change a custom role's name and permissions.</summary>
/// <param name="Name">At most 50 characters, without control characters, not used by another role of the tenant (ignoring case).</param>
/// <param name="Permissions">Permission names such as <c>pay.read</c>, at least one. They replace the stored ones; included permissions are added by the server.</param>
/// <param name="Version">The <c>version</c> the role had when it was read.</param>
public sealed record UpdateRoleRequest(string Name, IReadOnlyList<string> Permissions, [property: JsonRequired] uint Version);

public sealed class UpdateRoleValidator : AbstractValidator<UpdateRoleRequest>
{
    public UpdateRoleValidator()
    {
        RuleFor(request => request.Name).RoleName();
        RuleFor(request => request.Permissions).RolePermissionNames();
    }
}

/// <summary>
/// Lock the role → check the caller, the role and the version → check the new permissions and name → change and history → commit.
/// Two edits run one after the other, and the second finds a newer version (AC-35.7). A save that changes nothing writes no history.
/// </summary>
public sealed class UpdateRoleHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<Result<RoleResponse>> HandleAsync(Guid id, UpdateRoleRequest request, CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var actor = Guid.Parse(currentUser.RequireUserId());
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var locked = await db.LockForChangeAsync(tenantId, actor, id, request.Version, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<RoleResponse>(locked.Error);
        }

        var (role, caller) = (locked.Value.Role, locked.Value.Caller);
        var permissions = RoleChangeRules.Requested(caller, request.Permissions);
        if (permissions.IsFailure)
        {
            return Result.Failure<RoleResponse>(permissions.Error);
        }

        if (await db.RoleNameTakenAsync(tenantId, request.Name.Trim(), id, ct))
        {
            return Result.Failure<RoleResponse>(RolesErrors.NameTaken);
        }

        var (oldName, before, dropped) = (role.Name, role.Permissions, role.UnknownPermissions);
        role.Change(request.Name, permissions.Value);
        if (db.ChangeTracker.HasChanges())
        {
            var note = RoleHistory.Changed(oldName, before, role.Name, role.Permissions, dropped);
            db.Record(actor, tenantId, AuditAction.RoleChanged, id, time.GetUtcNow(), note);
            if (!await db.SaveUnlessNameTakenAsync(ct))
            {
                return Result.Failure<RoleResponse>(RolesErrors.NameTaken);
            }
        }

        var (members, pending) = await db.RoleUsageAsync(tenantId, id, ct);
        await transaction.CommitAsync(CancellationToken.None);
        // The caller's own role may be the one just changed.
        return Result.Success(RolesData.ToResponse(role, members, pending, caller.Id == id ? role.Permissions : caller.Permissions));
    }
}
