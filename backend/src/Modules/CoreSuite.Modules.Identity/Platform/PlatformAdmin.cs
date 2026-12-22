namespace CoreSuite.Modules.Identity.Platform;

/// <summary>
/// The platform right of one account, separate from every tenant role (AC-34.1): it opens <c>api/platform</c> and nothing in a
/// tenant. A row is given at first set-up or once at start-up (see <c>IdentitySeeder</c>) and has no screen.
/// </summary>
public sealed class PlatformAdmin
{
    public Guid UserId { get; init; }

    public DateTimeOffset GrantedAt { get; init; }
}
