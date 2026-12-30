using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Identity.Members;

/// <summary>
/// An offer to join one tenant with one role, sent to one email address. Only the SHA-256 hash of the link's token is stored.
/// <see cref="Status"/> changes only through <see cref="Resend"/>, <see cref="Revoke"/> and <see cref="Accept"/>, which fire the
/// state machine: <c>Accepted</c> and <c>Revoked</c> are final and any other move throws <see cref="DomainException"/> (409).
/// </summary>
public sealed class TenantInvitation : AuditableEntity
{
    public const int EmailMaxLength = 256;
    public const int TokenHashLength = 64;

    /// <summary>The partial unique index: one open invitation per tenant and email.</summary>
    public const string OpenInvitationIndex = "ux_tenant_invitations_open";

    /// <summary>The partial unique index: at most one pending invitation made by the platform per tenant (slice 42).</summary>
    public const string PlatformInvitationIndex = "ux_tenant_invitations_platform";

    /// <summary>Every link, first or resent, is valid for this long.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public static readonly Error NotPending = new(
        ErrorKind.Conflict, "invitation_not_pending", "This invitation was already accepted or revoked.");

    private StateMachine<InvitationStatus, InvitationTrigger>? _machine;

    // Used by EF Core when it materializes a row.
    private TenantInvitation()
    {
    }

    public Guid Id { get; private set; }

    public string TenantId { get; private set; } = string.Empty;

    /// <summary>The address as the inviter typed it (trimmed); the link goes only here.</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>The address as Identity compares it (<see cref="Normalize"/>), so case and spaces never create a second invitation.</summary>
    public string NormalizedEmail { get; private set; } = string.Empty;

    /// <summary>
    /// The role the invitee gets; the database guarantees it belongs to <see cref="TenantId"/>. Null only for an accepted or
    /// revoked invitation whose role was deleted since (slice 35); a pending one always has a role (check constraint).
    /// </summary>
    public Guid? RoleId { get; private set; }

    /// <summary>The role of a pending invitation.</summary>
    public Guid PendingRoleId => RoleId ?? throw new InvalidOperationException("This invitation has no role.");

    /// <summary>Lower-case hex SHA-256 of the link's token, unique across the installation.</summary>
    public string TokenHash { get; private set; } = string.Empty;

    public InvitationStatus Status { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>The user who invited, or last resent.</summary>
    public Guid InvitedBy { get; private set; }

    /// <summary>
    /// True when a platform administrator made it (first or replacement Owner). Only these show on the platform's company page and can be
    /// resent or revoked there; an Owner's own Owner invitations are the company's business (AC-34.18: nothing else changes).
    /// </summary>
    public bool ByPlatform { get; private set; }

    /// <summary>True when whoever accepts is limited to <see cref="SiteIds"/> (slice 55).</summary>
    public bool SiteLimited { get; private set; }

    /// <summary>The sites of that limit; always empty without one (check constraint).</summary>
    public Guid[] SiteIds { get; private set; } = [];

    private StateMachine<InvitationStatus, InvitationTrigger> Machine => _machine ??= BuildMachine();

    /// <summary>The form Identity compares emails in (trimmed, upper-case), also used for the unique index.</summary>
    public static string Normalize(string email) => email.Trim().ToUpperInvariant();

    public static TenantInvitation Create(string tenantId, string email, Guid roleId, string tokenHash, Guid invitedBy, DateTimeOffset now, bool byPlatform = false)
    {
        var trimmed = email.Trim();
        return new TenantInvitation
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            Email = trimmed,
            NormalizedEmail = Normalize(trimmed),
            RoleId = roleId,
            TokenHash = tokenHash,
            Status = InvitationStatus.Pending,
            ExpiresAt = now.ToUniversalTime().Add(Lifetime),
            InvitedBy = invitedBy,
            ByPlatform = byPlatform,
        };
    }

    /// <summary>Limits whoever accepts to these sites (slice 55); no site means nobody.</summary>
    public TenantInvitation LimitTo(IEnumerable<Guid> siteIds)
    {
        SiteLimited = true;
        SiteIds = [.. siteIds.Distinct()];
        return this;
    }

    /// <summary>True when the invitation is open but its link no longer works. Derived, never stored.</summary>
    public bool IsExpiredOn(DateTimeOffset now) => Status == InvitationStatus.Pending && ExpiresAt <= now;

    /// <summary>Replaces the token and starts a new <see cref="Lifetime"/>; the earlier link stops working. Allowed while pending, expired or not.</summary>
    public void Resend(string tokenHash, Guid resentBy, DateTimeOffset now)
    {
        Machine.Fire(InvitationTrigger.Resend);
        TokenHash = tokenHash;
        InvitedBy = resentBy;
        ExpiresAt = now.ToUniversalTime().Add(Lifetime);
    }

    public void Revoke() => Machine.Fire(InvitationTrigger.Revoke);

    public void Accept() => Machine.Fire(InvitationTrigger.Accept);

    private StateMachine<InvitationStatus, InvitationTrigger> BuildMachine()
    {
        var machine = new StateMachine<InvitationStatus, InvitationTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((_, _) => throw new DomainException(NotPending));
        machine.Configure(InvitationStatus.Pending)
            .PermitReentry(InvitationTrigger.Resend)
            .Permit(InvitationTrigger.Revoke, InvitationStatus.Revoked)
            .Permit(InvitationTrigger.Accept, InvitationStatus.Accepted);
        return machine;
    }
}

internal enum InvitationTrigger
{
    Resend,
    Revoke,
    Accept,
}
