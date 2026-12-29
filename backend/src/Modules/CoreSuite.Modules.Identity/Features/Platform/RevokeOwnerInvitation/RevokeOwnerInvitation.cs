using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Platform.RevokeOwnerInvitation;

/// <summary>Lock the company and its open Owner invitation → revoke through its state machine → history → commit (AC-34.26, AC-33.6).</summary>
public sealed class RevokeOwnerInvitationHandler(IdentityDbContext db, ICurrentUser currentUser, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var actor = Guid.Parse(currentUser.RequireUserId());
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockOpenAsync(id, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<TenantDetail>(locked.Error);
        }

        if (locked.Value.Tenant.LeavingRefusal() is { } leaving)
        {
            return Result.Failure<TenantDetail>(leaving);
        }

        var (tenant, invitation) = (locked.Value.Tenant, locked.Value.Invitation);
        try
        {
            invitation.Revoke();
        }
        catch (DomainException exception)
        {
            return Result.Failure<TenantDetail>(exception.Error);
        }

        db.Record(actor, id, AuditAction.InvitationRevoked, invitation.Id, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }
}
