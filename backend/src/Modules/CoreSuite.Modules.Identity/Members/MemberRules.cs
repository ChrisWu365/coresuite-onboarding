using CoreSuite.Modules.Identity.Tenants;

namespace CoreSuite.Modules.Identity.Members;

/// <summary>
/// The one rule about who may give which role and whom they may change, used for the <c>assignable</c> flags of the list and for
/// every refusal, so the screen and the server cannot disagree (AC-33.4). Code never decides by role name; it compares
/// permissions, and only the Owner role carries the extra rule that an Owner is needed to touch an Owner.
/// </summary>
public static class MemberRules
{
    /// <summary>
    /// True when <paramref name="caller"/> may give <paramref name="role"/>: it holds every permission of that role (nobody gives
    /// more than they hold), and an Owner role is only given by an Owner.
    /// </summary>
    public static bool CanGive(TenantRole caller, TenantRole role) =>
        (role.SystemKey != SystemRole.Owner || caller.SystemKey == SystemRole.Owner)
        && role.Permissions.All(caller.Permissions.Contains);

    /// <summary>
    /// True when <paramref name="caller"/> may change or remove a member who holds <paramref name="target"/>: it holds every
    /// permission of that role, so nobody demotes or removes someone above them (AC-35.22), and an Owner is only touched by an Owner.
    /// </summary>
    public static bool CanTouch(TenantRole caller, TenantRole target) =>
        (target.SystemKey != SystemRole.Owner || caller.SystemKey == SystemRole.Owner)
        && target.Permissions.All(caller.Permissions.Contains);
}
