using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Identity.Features.Platform.InviteOwner;

/// <summary>Invite the company's first Owner, or a replacement Owner while it still has Owners.</summary>
/// <param name="Email">The address the invitation link is sent to (at most 256 characters).</param>
/// <param name="Reason">Why. Required while the company has Owners (a replacement); kept in the history; at most 500 characters.</param>
public sealed record InviteOwnerRequest(string Email, string? Reason = null);

public sealed class InviteOwnerValidator : AbstractValidator<InviteOwnerRequest>
{
    public InviteOwnerValidator()
    {
        RuleFor(request => request.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(TenantInvitation.EmailMaxLength).WithMessage($"Email must be at most {TenantInvitation.EmailMaxLength} characters.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
        RuleFor(request => request.Reason).MaximumLength(AuditLog.NoteMaxLength).WithMessage($"The reason must be at most {AuditLog.NoteMaxLength} characters.");
    }
}

/// <summary>
/// Lock the company row (<c>FOR NO KEY UPDATE</c>, as slice 33 does before counting owners) → a reason when the company has Owners, company open,
/// no open invitation → insert → send → history → commit, in one transaction (AC-34.8, AC-34.17, AC-34.26): a send that fails rolls the invitation
/// back, so nothing is saved for an address that was never told. The link goes by email only. An Owner accepting at the same moment waits for, or
/// is waited for by, the same lock order (tenant, then invitation), so the company never gets two first Owners from the platform.
/// With Owners already there this is a replacement (AC-34.17): the reason is the history's note, and once the commit is done every current Owner is
/// told by email (AC-34.18), so one of them can revoke it on the Members page. That email is queued after the commit like the other account emails:
/// it must not wait for the mail server under the company lock, and it must not be sent for an invitation that was rolled back.
/// </summary>
public sealed class InviteOwnerHandler(
    IdentityDbContext db, ICurrentUser currentUser, InvitationMail mail, AccountEmailChannel notices, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, InviteOwnerRequest request, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var actor = Guid.Parse(currentUser.RequireUserId());
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockTenantAsync(id, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (tenant is null)
        {
            return Result.Failure<TenantDetail>(PlatformErrors.TenantNotFound);
        }

        if (tenant.LeavingRefusal() is { } leaving)
        {
            return Result.Failure<TenantDetail>(leaving);
        }

        var replacement = await db.CountOwnersAsync(id, ct) > 0;
        var reason = request.Reason?.Trim();
        if (replacement && string.IsNullOrEmpty(reason))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.ReasonRequired);
        }

        // Read the access rule from the directory like everyone else: the one place that applies it.
        if (!(await directory.ListIdsWithAccessAsync(ct)).Contains(id))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.TenantNotOpen);
        }

        var normalized = TenantInvitation.Normalize(request.Email);
        if (await db.OpenPlatformInvitationAsync(id, ct) is not null
            || await db.TenantInvitations.AnyAsync(row => row.TenantId == id && row.NormalizedEmail == normalized && row.Status == InvitationStatus.Pending, ct))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.OwnerInvitationPending);
        }

        if (await db.IsMemberByEmailAsync(id, normalized, ct))
        {
            return Result.Failure<TenantDetail>(MembersErrors.AlreadyMember);
        }

        var role = await db.TenantRoles.AsNoTracking().SingleAsync(row => row.TenantId == id && row.SystemKey == SystemRole.Owner, ct);
        var token = LinkToken.Generate();
        var invitation = TenantInvitation.Create(id, request.Email, role.Id, LinkToken.Hash(token), actor, now, byPlatform: true);
        db.TenantInvitations.Add(invitation);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: TenantInvitation.OpenInvitationIndex or TenantInvitation.PlatformInvitationIndex,
        })
        {
            return Result.Failure<TenantDetail>(PlatformErrors.OwnerInvitationPending);
        }

        if (await mail.SendAsync(invitation, role.Name, token, ct) is { } failure)
        {
            return Result.Failure<TenantDetail>(PlatformErrors.EmailFailed(failure));
        }

        var owners = replacement ? await db.OwnerEmailsAsync(id, ct) : [];
        db.RecordPlatform(
            actor, id, replacement ? AuditAction.TenantOwnerReplacementInvited : AuditAction.TenantOwnerInvited, now, replacement ? reason : null, invitation.Id);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        foreach (var owner in owners)
        {
            notices.Enqueue(AccountEmailTexts.OwnerReplacementInvited(owner, tenant.Name, invitation.Email));
        }

        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }
}
