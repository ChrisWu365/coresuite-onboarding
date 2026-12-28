using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Members;

/// <summary>Everything the Members page shows.</summary>
/// <param name="Members">The active members of the tenant, oldest membership first.</param>
/// <param name="Invitations">The open (pending) invitations, newest first; an expired one is still listed until it is revoked.</param>
/// <param name="Roles">Every role of the tenant, with whether the caller may give it.</param>
public sealed record MembersResponse(
    IReadOnlyList<MemberResponse> Members,
    IReadOnlyList<InvitationResponse> Invitations,
    IReadOnlyList<MemberRoleResponse> Roles);

/// <summary>An active member of the tenant.</summary>
/// <param name="UserId">The member's user id.</param>
/// <param name="Email">The member's sign-in email address.</param>
/// <param name="RoleId">The id of the member's role in this tenant.</param>
/// <param name="RoleName">The name of the member's role.</param>
/// <param name="IsOwner">True when the role is <c>Owner</c>.</param>
/// <param name="Since">When the membership started.</param>
/// <param name="IsYou">True for the caller.</param>
/// <param name="Changeable">
/// True when the caller may change this member's role or remove them, as far as the member's role goes: the caller holds every
/// permission of that role, and only an Owner changes an Owner. The endpoints still require <c>members.manage</c>. Leaving does
/// not depend on it.
/// </param>
public sealed record MemberResponse(Guid UserId, string Email, Guid RoleId, string RoleName, bool IsOwner, DateTimeOffset Since, bool IsYou, bool Changeable);

/// <summary>An invitation that has not been accepted or revoked. The link itself is never returned: it goes only to the invited address.</summary>
/// <param name="Id">The invitation id, used to resend or revoke it.</param>
/// <param name="Email">The invited address.</param>
/// <param name="RoleId">The id of the role the invitee will get.</param>
/// <param name="RoleName">The name of that role.</param>
/// <param name="InvitedByEmail">The email of the member who invited or last resent it; empty when that account no longer exists.</param>
/// <param name="ExpiresAt">When the current link stops working.</param>
/// <param name="Expired">True when <c>expiresAt</c> has passed. An expired invitation can still be resent or revoked.</param>
public sealed record InvitationResponse(Guid Id, string Email, Guid RoleId, string RoleName, string InvitedByEmail, DateTimeOffset ExpiresAt, bool Expired);

/// <summary>A role of the tenant.</summary>
/// <param name="Id">The role id, sent as <c>roleId</c> when inviting or changing a role.</param>
/// <param name="Name">The role's name.</param>
/// <param name="Assignable">True when the caller may give this role (it holds no permission the caller lacks, and only an Owner may give Owner).</param>
public sealed record MemberRoleResponse(Guid Id, string Name, bool Assignable);

/// <summary>Why a members request is refused.</summary>
public static class MembersErrors
{
    public static readonly Error AlreadyMember = new(
        ErrorKind.Conflict, "already_member", "This email address already belongs to a member of this company.", "email");

    public static readonly Error AlreadyInvited = new(
        ErrorKind.Conflict, "already_invited", "This email address has an open invitation. Resend it instead.", "email");

    /// <summary>A role with a permission the caller lacks, or an Owner action by someone who is not an Owner.</summary>
    public static readonly Error RoleNotAllowed = PermissionErrors.PermissionDenied;

    public static readonly Error RoleNotInTenant = new(
        ErrorKind.Validation, "role_not_found", "Choose one of this company's roles.", "roleId");

    public static readonly Error InvitationNotFound = new(
        ErrorKind.NotFound, "invitation_not_found", "That invitation was not found.");

    public static readonly Error MemberNotFound = new(
        ErrorKind.NotFound, "member_not_found", "That member was not found.");

    public static readonly Error LastOwner = new(
        ErrorKind.Conflict, "last_owner", "A company must keep at least one Owner.",
        Extensions: new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "last_owner" });

    public static readonly Error EmailFailed = new(
        ErrorKind.BadGateway, "invitation_email_failed", "The invitation email could not be sent. Try again later.");
}
