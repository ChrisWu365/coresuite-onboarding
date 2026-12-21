namespace CoreSuite.Modules.Identity.Members;

/// <summary>The address of the invitation page, on the public address of the application as every account link is (<c>PublicUrl</c>).</summary>
public static class InvitationLinks
{
    public static string For(string origin, string token) => $"{origin}/account/invitation?token={token}";
}
