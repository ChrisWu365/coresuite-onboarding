using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Identity.Features.Members.InviteMember;

/// <summary>Invite one person to the tenant.</summary>
/// <param name="Email">The address the invitation link is sent to (at most 256 characters).</param>
/// <param name="RoleId">The role the invitee gets on accepting; must be a role of this tenant that the caller may give.</param>
/// <param name="SiteLimited">True to limit the invitee to <c>siteIds</c>; they then see only the people at those sites.</param>
/// <param name="SiteIds">The sites of the limit, at most 100; leave out without a limit. A limit without any site means they see nobody.</param>
public sealed record InviteMemberRequest(
    string Email, [property: JsonRequired] Guid RoleId, [property: JsonRequired] bool SiteLimited, IReadOnlyList<Guid>? SiteIds = null);

public sealed class InviteMemberValidator : AbstractValidator<InviteMemberRequest>
{
    public InviteMemberValidator()
    {
        RuleFor(request => request.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(TenantInvitation.EmailMaxLength).WithMessage($"Email must be at most {TenantInvitation.EmailMaxLength} characters.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
        RuleFor(request => request.RoleId).NotEmpty().WithMessage("Role is required.");
        RuleFor(request => request.SiteIds).Custom((ids, context) =>
            SiteLimitChoice.Check(context, context.InstanceToValidate.SiteLimited, ids));
    }
}

/// <summary>
/// Insert → send → history → commit, in one transaction (AC-33.2): a send that fails rolls the invitation back, so nothing is
/// saved for an address that was never told. The link goes by email only and is never returned: whoever holds it can create the
/// account for that address.
/// </summary>
public sealed class InviteMemberHandler(
    IdentityDbContext db,
    CurrentMember current,
    ICurrentUser currentUser,
    InvitationMail mail,
    TimeProvider time,
    ISiteDirectory directory)
{
    public async Task<Result<InvitationResponse>> HandleAsync(InviteMemberRequest request, CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var actor = Guid.Parse(currentUser.RequireUserId());
        var now = time.GetUtcNow();
        // Read before the transaction, through the module that owns the sites.
        var siteIds = request.SiteIds?.Distinct().ToArray() ?? [];
        var siteNames = siteIds.Length == 0 ? [] : SiteLimitChoice.NamesOf(await directory.ListAsync(ct), siteIds);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Read now, not from the request's start: a member demoted a moment ago no longer invites.
        var caller = await db.RoleOfAsync(tenantId, actor, ct);
        if (caller is null || !caller.Permissions.Contains(PermissionKey.MembersInvite))
        {
            return Result.Failure<InvitationResponse>(MembersErrors.RoleNotAllowed);
        }

        // Held until the commit, so the role cannot be deleted while the invitation that offers it is being made (AC-35.10).
        var role = await db.LockRoleForUseAsync(tenantId, request.RoleId, ct);
        if (role is null)
        {
            return Result.Failure<InvitationResponse>(MembersErrors.RoleNotInTenant);
        }

        if (!MemberRules.CanGive(caller, role))
        {
            return Result.Failure<InvitationResponse>(MembersErrors.RoleNotAllowed);
        }

        if (request.SiteLimited && role.SystemKey == SystemRole.Owner)
        {
            return Result.Failure<InvitationResponse>(MembersErrors.OwnerInvitationLimited);
        }

        if (siteNames is null)
        {
            return Result.Failure<InvitationResponse>(MembersErrors.UnknownSite);
        }

        var normalized = TenantInvitation.Normalize(request.Email);
        if (await db.IsMemberByEmailAsync(tenantId, normalized, ct))
        {
            return Result.Failure<InvitationResponse>(MembersErrors.AlreadyMember);
        }

        // Expired or not: an open invitation still blocks a new one (AC-33.3); the answer advises resending it.
        if (await db.TenantInvitations.AnyAsync(row => row.TenantId == tenantId && row.NormalizedEmail == normalized && row.Status == InvitationStatus.Pending, ct))
        {
            return Result.Failure<InvitationResponse>(MembersErrors.AlreadyInvited);
        }

        var token = LinkToken.Generate();
        var invitation = TenantInvitation.Create(tenantId, request.Email, role.Id, LinkToken.Hash(token), actor, now);
        if (request.SiteLimited)
        {
            invitation.LimitTo(siteIds);
        }

        db.TenantInvitations.Add(invitation);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: TenantInvitation.OpenInvitationIndex })
        {
            // Two requests for one address at once: the index decides, the loser gets the same answer as the pre-check's.
            return Result.Failure<InvitationResponse>(MembersErrors.AlreadyInvited);
        }

        if (await mail.SendAsync(invitation, role.Name, token, ct) is { } reason)
        {
            return Result.Failure<InvitationResponse>(MembersErrors.EmailFailed(reason));
        }

        // The role's name, so the history can be read after the role is gone (AC-35.21).
        db.Record(actor, tenantId, AuditAction.MemberInvited, invitation.Id, now, request.SiteLimited ? SiteHistory.Invited(role.Name, siteNames) : role.Name);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToResponseAsync(invitation, role, now, ct));
    }
}
