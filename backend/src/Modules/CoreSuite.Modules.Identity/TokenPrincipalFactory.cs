using System.Collections.Immutable;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Modules.Identity;

/// <summary>Builds the claims principal OpenIddict turns into the access, identity and refresh tokens.</summary>
public sealed class TokenPrincipalFactory(
    UserManager<IdentityUser<Guid>> userManager,
    SignInManager<IdentityUser<Guid>> signInManager)
{
    /// <summary>
    /// The private claim that carries the user's security stamp into the authorization code and the refresh token, and nowhere
    /// else: it has no destination, so it is in neither the access token nor the identity token that the browser reads.
    /// </summary>
    public const string StampClaim = "coresuite_stamp";

    /// <summary>For the authorize endpoint (the sign-in cookie was checked against the stamp by the framework). Returns <c>null</c> when the user no longer exists or may no longer sign in (e.g. locked out).</summary>
    public async Task<ClaimsPrincipal?> CreateAsync(string? userId, ImmutableArray<string> scopes) =>
        await BuildAsync(userId, scopes, presentedStamp: null, checkStamp: false);

    /// <summary>
    /// For the token endpoint: the principal stored in the authorization code or refresh token being redeemed. It gets
    /// nothing new when the stamp in it differs from the database or is missing, which happens after every password change or
    /// reset (AC-32.3, AC-32.15) and for tokens issued before the stamp was carried.
    /// </summary>
    public async Task<ClaimsPrincipal?> CreateFromGrantAsync(ClaimsPrincipal grant) =>
        await BuildAsync(grant.GetClaim(Claims.Subject), grant.GetScopes(), grant.FindFirst(StampClaim)?.Value, checkStamp: true);

    private async Task<ClaimsPrincipal?> BuildAsync(string? userId, ImmutableArray<string> scopes, string? presentedStamp, bool checkStamp)
    {
        var user = userId is null ? null : await userManager.FindByIdAsync(userId);
        // Without the second step no token is issued, whatever way the user came (AC-38.3): a session or a refresh token from before the
        // step was required ends here, and so does an account the reset script has put back to set-up.
        if (user is null || !user.TwoFactorEnabled || !await signInManager.CanSignInAsync(user) || await userManager.IsLockedOutAsync(user))
        {
            return null;
        }

        var stamp = await userManager.GetSecurityStampAsync(user);
        if (checkStamp && !string.Equals(presentedStamp, stamp, StringComparison.Ordinal))
        {
            return null;
        }

        // No role claim: what a user may do is read from the tenant membership on every request (slice 31), never from the token.
        var identity = new ClaimsIdentity(authenticationType: "OpenIddict", nameType: Claims.Name);
        identity.SetClaim(Claims.Subject, user.Id.ToString())
            .SetClaim(Claims.Email, user.Email)
            .SetClaim(Claims.Name, user.UserName)
            .SetClaim(StampClaim, stamp);

        identity.SetScopes(scopes);
        identity.SetDestinations(GetDestinations);
        return new ClaimsPrincipal(identity);
    }

    // Every claim goes into the access token (the API authorizes on it); the identity token only
    // receives what the client asked for through the profile scope.
    private static IEnumerable<string> GetDestinations(Claim claim)
    {
        // No destination: OpenIddict still keeps the claim in the authorization code and the refresh token, which is all it is for.
        if (claim.Type == StampClaim)
        {
            yield break;
        }

        yield return Destinations.AccessToken;

        if (claim.Type is Claims.Name or Claims.Email && claim.Subject is not null && claim.Subject.HasScope(Scopes.Profile))
        {
            yield return Destinations.IdentityToken;
        }
    }
}
