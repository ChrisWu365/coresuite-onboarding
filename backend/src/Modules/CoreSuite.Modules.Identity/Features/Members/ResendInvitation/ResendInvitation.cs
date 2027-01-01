using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Members.ResendInvitation;

/// <summary>
/// Lock the invitation → new token and expiry → send → history → commit (AC-33.5). The new token only replaces the old one when the
/// transaction commits, so a failed send leaves the earlier link working. The lock is held across the send: that is what keeps two
/// resends from each mailing a link while only one of them can be the valid one.
/// </summary>
public sealed class ResendInvitationHandler(
    IdentityDbContext db,
    CurrentMember current,
    ICurrentUser currentUser,
    InvitationMail mail,
    TimeProvider time)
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

        var (invitation, role) = (locked.Value.Invitation, locked.Value.Role);
        var token = LinkToken.Generate();
        try
        {
            invitation.Resend(LinkToken.Hash(token), actor, now);
        }
        catch (DomainException exception)
        {
            return Result.Failure<InvitationResponse>(exception.Error);
        }

        if (await mail.SendAsync(invitation, role.Name, token, ct) is { } reason)
        {
            return Result.Failure<InvitationResponse>(MembersErrors.EmailFailed(reason));
        }

        db.Record(actor, tenantId, AuditAction.InvitationResent, invitation.Id, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToResponseAsync(invitation, role, now, ct));
    }
}
