using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Members.RevokeInvitation;

/// <summary>Lock the invitation → <c>Revoked</c> → history → commit (AC-33.6). An acceptance at the same moment waits on the same lock, so exactly one of them wins (AC-33.12).</summary>
public sealed class RevokeInvitationHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<Result<InvitationResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var actor = Guid.Parse(currentUser.RequireUserId());
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var locked = await db.LockForActionAsync(tenantId, actor, id, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<InvitationResponse>(locked.Error);
        }

        try
        {
            locked.Value.Invitation.Revoke();
        }
        catch (DomainException exception)
        {
            return Result.Failure<InvitationResponse>(exception.Error);
        }

        db.Record(actor, tenantId, AuditAction.InvitationRevoked, id, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToResponseAsync(locked.Value.Invitation, locked.Value.Role.Name, now, ct));
    }
}
