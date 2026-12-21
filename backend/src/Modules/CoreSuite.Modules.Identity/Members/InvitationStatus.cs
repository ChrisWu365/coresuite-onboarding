namespace CoreSuite.Modules.Identity.Members;

/// <summary>Stored by name. "Expired" is not a status: it is a <see cref="Pending"/> invitation whose expiry has passed.</summary>
public enum InvitationStatus
{
    Pending,
    Accepted,
    Revoked,
}
