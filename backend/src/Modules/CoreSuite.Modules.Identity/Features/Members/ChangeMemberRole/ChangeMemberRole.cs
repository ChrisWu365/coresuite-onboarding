using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Members.ChangeMemberRole;

/// <summary>Give a member another role of the tenant.</summary>
/// <param name="RoleId">The new role; must be a role of this tenant that the caller may give.</param>
public sealed record ChangeMemberRoleRequest([property: JsonRequired] Guid RoleId);

public sealed class ChangeMemberRoleValidator : AbstractValidator<ChangeMemberRoleRequest>
{
    public ChangeMemberRoleValidator()
    {
        RuleFor(request => request.RoleId).NotEmpty().WithMessage("Role is required.");
    }
}

/// <summary>
/// Lock the tenant row → read the caller, the member and the new role now → refuse → change → history → commit. The member is looked
/// up first (404) so another tenant's id answers like an unknown one; the new role is checked next (400, 403). Taking the Owner
/// role from the last Owner is refused after the lock, so two owners demoting each other at the same moment leave one (AC-33.17).
/// </summary>
public sealed class ChangeMemberRoleHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<Result<MemberResponse>> HandleAsync(Guid userId, ChangeMemberRoleRequest request, CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var actor = Guid.Parse(currentUser.RequireUserId());
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockTenantAsync(tenantId, ct);

        var caller = await db.RoleOfAsync(tenantId, actor, ct);
        if (caller is null || !caller.Permissions.Contains(PermissionKey.MembersManage))
        {
            return Result.Failure<MemberResponse>(MembersErrors.RoleNotAllowed);
        }

        var membership = await db.TenantMembers.SingleOrDefaultAsync(row => row.TenantId == tenantId && row.UserId == userId, ct);
        var held = membership is null ? null : await db.RoleInTenantAsync(tenantId, membership.RoleId, ct);
        if (membership is null || held is null)
        {
            return Result.Failure<MemberResponse>(MembersErrors.MemberNotFound);
        }

        // After the tenant lock: the role cannot be deleted before this change is committed (AC-35.10).
        var role = await db.LockRoleForUseAsync(tenantId, request.RoleId, ct);
        if (role is null)
        {
            return Result.Failure<MemberResponse>(MembersErrors.RoleNotInTenant);
        }

        if (Refusal(caller, held, role, membership.SiteLimited) is { } refusal)
        {
            return Result.Failure<MemberResponse>(refusal);
        }

        var email = await db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.Email).SingleAsync(ct) ?? string.Empty;
        if (role.Id != held.Id)
        {
            if (held.SystemKey == SystemRole.Owner && await db.CountOwnersAsync(tenantId, ct) <= 1)
            {
                return Result.Failure<MemberResponse>(MembersErrors.LastOwner);
            }

            membership.RoleId = role.Id;
            db.Record(actor, tenantId, AuditAction.MemberRoleChanged, userId, now, $"{held.Name} → {role.Name}");
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(MembersData.ToResponse(membership, email, role, actor, userId == actor ? new HeldRole(role, role.Permissions) : caller));
    }

    private static Error? Refusal(HeldRole caller, TenantRole held, TenantRole role, bool siteLimited)
    {
        if (!MemberRules.CanGive(caller, role) || !MemberRules.CanTouch(caller, held))
        {
            return MembersErrors.RoleNotAllowed;
        }

        // An Owner sees everyone, so the limit has to be removed first (AC-55.3).
        return siteLimited && role.SystemKey == SystemRole.Owner ? MembersErrors.OwnerNotLimitable : null;
    }
}
