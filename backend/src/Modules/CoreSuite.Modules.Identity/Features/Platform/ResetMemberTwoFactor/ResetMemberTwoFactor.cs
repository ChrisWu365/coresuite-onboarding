using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform.ResetMemberTwoFactor;

/// <summary>Reset a member's second sign-in step.</summary>
/// <param name="Reason">Why the second step is reset (required, at most 500 characters); it is kept in the history.</param>
public sealed record ResetMemberTwoFactorRequest(string Reason);

public sealed class ResetMemberTwoFactorValidator : AbstractValidator<ResetMemberTwoFactorRequest>
{
    public ResetMemberTwoFactorValidator()
    {
        RuleFor(request => request.Reason)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Give a reason for resetting the second sign-in step.")
            .MaximumLength(AuditLog.NoteMaxLength).WithMessage($"The reason must be at most {AuditLog.NoteMaxLength} characters.");
    }
}

/// <summary>
/// Resets a member's two-factor sign-in (AC-34.24): what <c>deploy/reset-two-factor.sql</c> did by hand, through the user store. The company must exist
/// and the user be one of its members (404), not the caller (409 <c>reset_own_account</c>: the administrator's own account is reset on the server,
/// so no one can lock the platform out through this page), and have a second step (409). One transaction removes the authenticator key and the
/// recovery codes, the last accepted step and the flag, and takes a new security stamp, which ends every cookie and trusted browser; the history row
/// is part of it. After the commit the user's refresh tokens end and they are told by email. The account is global: the reset applies in every company
/// of the user, and the history row names the company it was done from.
/// </summary>
public sealed class ResetMemberTwoFactorHandler(
    IdentityDbContext db, UserManager<IdentityUser<Guid>> users, ICurrentUser currentUser, TokenRevoker revoker, AccountEmailChannel emails, TimeProvider time)
{
    // The names ASP.NET Core Identity's user store gives its two secrets (see ProtectedUserStore, deploy/reset-two-factor.sql).
    private const string StoreProvider = "[AspNetUserStore]";

    public async Task<Result> HandleAsync(string id, Guid userId, ResetMemberTwoFactorRequest request, CancellationToken ct)
    {
        var actor = Guid.Parse(currentUser.RequireUserId());
        if (!await db.Tenants.AnyAsync(tenant => tenant.Id == id, ct))
        {
            return Result.Failure(PlatformErrors.TenantNotFound);
        }

        if (!await db.TenantMembers.AnyAsync(member => member.TenantId == id && member.UserId == userId, ct))
        {
            return Result.Failure(PlatformErrors.MemberNotFound);
        }

        if (userId == actor)
        {
            return Result.Failure(PlatformErrors.ResetOwnAccount);
        }

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is not { TwoFactorEnabled: true })
        {
            return Result.Failure(PlatformErrors.TwoFactorNotSetUp);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The company first: when it was deleted while this waited, nothing about it may be written any more.
        if (!await db.LockCompanyForWriteAsync(id, ct))
        {
            return Result.Failure(PlatformErrors.TenantNotFound);
        }

        // The first change checks the user's concurrency stamp: of two administrators resetting at once, only one gets past it.
        if (!(await users.SetTwoFactorEnabledAsync(user, false)).Succeeded)
        {
            return Result.Failure(PlatformErrors.TwoFactorNotSetUp);
        }

        await users.RemoveAuthenticationTokenAsync(user, StoreProvider, "AuthenticatorKey");
        await users.RemoveAuthenticationTokenAsync(user, StoreProvider, "RecoveryCodes");
        await db.AuthenticatorSteps.Where(step => step.UserId == userId).ExecuteDeleteAsync(ct);
        var stamped = await users.UpdateSecurityStampAsync(user);
        if (!stamped.Succeeded)
        {
            return Result.Failure(PlatformErrors.TwoFactorNotSetUp);
        }

        db.RecordPlatform(actor, id, AuditAction.TwoFactorReset, time.GetUtcNow(), request.Reason.Trim(), userId);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);

        await revoker.RevokeAllAsync(userId.ToString(), CancellationToken.None);
        if (user.Email is not null)
        {
            emails.Enqueue(AccountEmailTexts.TwoFactorReset(user.Email));
        }

        return Result.Success();
    }
}
