using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Identity.Members;

/// <summary>What a link's token stands for right now. <see cref="Gone"/> holds the reason; none of them names the company.</summary>
public enum InvitationState
{
    NotFound,
    Gone,
    ClosedCompany,
    Open,
}

public enum GoneReason
{
    Expired,
    Revoked,
    Used,
}

/// <summary>An invitation as the page shows it. Company, role and address are filled only for an open invitation or a closed company's.</summary>
public sealed record InvitationView(InvitationState State, GoneReason? Gone = null, string TenantId = "", string TenantName = "", string RoleName = "", string Email = "", bool AccountExists = false);

public enum AcceptOutcome
{
    Joined,
    Refused,
    WrongAccount,

    /// <summary>The address already has an account: the password cannot be set through the link (AC-33.9).</summary>
    AccountExists,

    /// <summary>The invitation is not open any more or never was; see <see cref="AcceptResult.View"/>.</summary>
    NotOpen,
}

public sealed record AcceptResult(AcceptOutcome Outcome, InvitationView View, IdentityUser<Guid>? User = null, IReadOnlyList<IdentityError>? Errors = null);

/// <summary>
/// Accepting an invitation (AC-33.8 to AC-33.13). Every acceptance runs in one transaction that locks the invitation row first and
/// reads its status after, so two acceptances at once, or an acceptance racing a revocation, end in exactly one state (AC-33.12).
/// </summary>
public sealed class InvitationAcceptance(IdentityDbContext db, UserManager<IdentityUser<Guid>> users, TimeProvider time)
{
    /// <summary>Looks at a token without changing anything. An unknown token, whatever its shape, is <see cref="InvitationState.NotFound"/>.</summary>
    public async Task<InvitationView> LookupAsync(string? token, CancellationToken ct)
    {
        var invitation = string.IsNullOrWhiteSpace(token)
            ? null
            : await db.TenantInvitations.AsNoTracking().SingleOrDefaultAsync(row => row.TokenHash == LinkToken.Hash(token), ct);
        return await ViewOfAsync(invitation, ct);
    }

    /// <summary>The company name when the user is a member of that tenant (for the "you joined" page); null otherwise.</summary>
    public Task<string?> JoinedAsync(Guid userId, string tenantId, CancellationToken ct) =>
        (from member in db.TenantMembers
         where member.UserId == userId && member.TenantId == tenantId
         join tenant in db.Tenants on member.TenantId equals tenant.Id
         select tenant.Name).AsNoTracking().SingleOrDefaultAsync(ct);

    /// <summary>A visitor with no account sets a password: the user (address confirmed by the link), the membership and the acceptance are saved together.</summary>
    public async Task<AcceptResult> AcceptNewAccountAsync(string? token, string password, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var invitation = await LockAsync(token, ct);
        var view = await ViewOfAsync(invitation, ct);
        if (view.State != InvitationState.Open || invitation is null)
        {
            return new AcceptResult(AcceptOutcome.NotOpen, view);
        }

        if (view.AccountExists)
        {
            return new AcceptResult(AcceptOutcome.AccountExists, view);
        }

        var user = new IdentityUser<Guid> { UserName = invitation.Email, Email = invitation.Email, EmailConfirmed = true };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            // A second account made for the same address at the same moment is not a password problem: the address now has one.
            var taken = created.Errors.Any(error => error.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName));
            return new AcceptResult(taken ? AcceptOutcome.AccountExists : AcceptOutcome.Refused, view, Errors: [.. created.Errors]);
        }

        await JoinAsync(invitation, user.Id, addMembership: true, ct);
        await transaction.CommitAsync(CancellationToken.None);
        return new AcceptResult(AcceptOutcome.Joined, view, user);
    }

    /// <summary>An existing account that is signed in accepts. Another account's invitation is refused; someone who is a member already keeps their role.</summary>
    public async Task<AcceptResult> AcceptExistingAsync(string? token, IdentityUser<Guid> user, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var invitation = await LockAsync(token, ct);
        var view = await ViewOfAsync(invitation, ct);
        if (view.State != InvitationState.Open || invitation is null)
        {
            return new AcceptResult(AcceptOutcome.NotOpen, view);
        }

        if (user.Email is null || TenantInvitation.Normalize(user.Email) != invitation.NormalizedEmail)
        {
            return new AcceptResult(AcceptOutcome.WrongAccount, view);
        }

        var isMember = await db.TenantMembers.AnyAsync(member => member.TenantId == invitation.TenantId && member.UserId == user.Id, ct);
        try
        {
            await JoinAsync(invitation, user.Id, addMembership: !isMember, ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // The account was deleted with a company meanwhile (slice 60): answered like an unknown invitation.
            return new AcceptResult(AcceptOutcome.NotOpen, new InvitationView(InvitationState.NotFound));
        }

        await transaction.CommitAsync(CancellationToken.None);
        return new AcceptResult(AcceptOutcome.Joined, view, user);
    }

    private async Task<TenantInvitation?> LockAsync(string? token, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(token) ? null : await db.LockInvitationByTokenAsync(LinkToken.Hash(token), ct);

    private async Task JoinAsync(TenantInvitation invitation, Guid userId, bool addMembership, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (addMembership)
        {
            db.TenantMembers.Add(new TenantMember
            {
                TenantId = invitation.TenantId,
                UserId = userId,
                RoleId = invitation.PendingRoleId,
                CreatedAt = now,
                SiteLimited = invitation.SiteLimited,
                SiteIds = invitation.SiteIds,
            });
        }

        invitation.Accept();
        // The actor is the person who accepted; the subject is the invitation (AC-33.20).
        db.AuditLogs.Add(AuditLog.Create(userId, AuditAction.InvitationAccepted, now, invitation.TenantId, invitation.Id));
        await db.SaveChangesAsync(ct);
    }

    // A used, withdrawn or lapsed link never names the company, and a company without access is told to be contacted (AC-33.11, AC-33.13).
    private async Task<InvitationView> ViewOfAsync(TenantInvitation? invitation, CancellationToken ct)
    {
        if (invitation is null)
        {
            return new InvitationView(InvitationState.NotFound);
        }

        var now = time.GetUtcNow();
        if (invitation.Status != InvitationStatus.Pending)
        {
            return new InvitationView(InvitationState.Gone, invitation.Status == InvitationStatus.Revoked ? GoneReason.Revoked : GoneReason.Used);
        }

        if (invitation.IsExpiredOn(now))
        {
            return new InvitationView(InvitationState.Gone, GoneReason.Expired);
        }

        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == invitation.TenantId, ct);
        var state = tenant.IsOpenOn(now) ? InvitationState.Open : InvitationState.ClosedCompany;
        var role = await db.TenantRoles.AsNoTracking().Where(row => row.TenantId == invitation.TenantId && row.Id == invitation.RoleId).Select(row => row.Name).SingleOrDefaultAsync(ct);
        // The invitation was read without a lock: revoked and its role deleted in between, it has none to show.
        if (role is null)
        {
            return new InvitationView(InvitationState.Gone, GoneReason.Revoked);
        }

        var accountExists = await db.Users.AsNoTracking().AnyAsync(user => user.NormalizedEmail == invitation.NormalizedEmail, ct);
        return new InvitationView(state, null, tenant.Id, tenant.Name, role, invitation.Email, accountExists);
    }
}
