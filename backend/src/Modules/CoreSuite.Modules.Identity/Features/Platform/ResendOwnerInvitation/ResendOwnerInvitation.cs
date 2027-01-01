using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Platform.ResendOwnerInvitation;

/// <summary>
/// Lock the company and its open Owner invitation → new token and expiry → send → history → commit (AC-34.26, AC-33.5). The new token only
/// replaces the old one when the transaction commits, so a failed send leaves the earlier link working.
/// </summary>
public sealed class ResendOwnerInvitationHandler(IdentityDbContext db, ICurrentUser currentUser, InvitationMail mail, ITenantDirectory directory, TimeProvider time)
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

        var (tenant, invitation, role) = (locked.Value.Tenant, locked.Value.Invitation, locked.Value.Role);
        var token = LinkToken.Generate();
        try
        {
            invitation.Resend(LinkToken.Hash(token), actor, now);
        }
        catch (DomainException exception)
        {
            return Result.Failure<TenantDetail>(exception.Error);
        }

        if (await mail.SendAsync(invitation, role.Name, token, ct) is { } reason)
        {
            return Result.Failure<TenantDetail>(PlatformErrors.EmailFailed(reason));
        }

        db.Record(actor, id, AuditAction.InvitationResent, invitation.Id, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }
}
