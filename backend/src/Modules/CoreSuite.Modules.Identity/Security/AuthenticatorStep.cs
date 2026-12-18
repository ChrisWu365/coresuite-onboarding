namespace CoreSuite.Modules.Identity.Security;

/// <summary>The last accepted authenticator time step of a user, so a code is accepted only once.</summary>
public sealed class AuthenticatorStep
{
    private AuthenticatorStep()
    {
    }

    public Guid UserId { get; private set; }

    public long LastStep { get; private set; }

    public static AuthenticatorStep Create(Guid userId, long lastStep) => new() { UserId = userId, LastStep = lastStep };
}
