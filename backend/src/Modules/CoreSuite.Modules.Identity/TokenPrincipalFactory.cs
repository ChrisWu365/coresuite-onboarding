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
    /// <summary>Returns <c>null</c> when the user no longer exists or may no longer sign in (e.g. locked out).</summary>
    public async Task<ClaimsPrincipal?> CreateAsync(string? userId, ImmutableArray<string> scopes)
    {
        var user = userId is null ? null : await userManager.FindByIdAsync(userId);
        if (user is null || !await signInManager.CanSignInAsync(user) || await userManager.IsLockedOutAsync(user))
        {
            return null;
        }

        var identity = new ClaimsIdentity(
            authenticationType: "OpenIddict", nameType: Claims.Name, roleType: Claims.Role);
        identity.SetClaim(Claims.Subject, user.Id.ToString())
            .SetClaim(Claims.Email, user.Email)
            .SetClaim(Claims.Name, user.UserName)
            .SetClaims(Claims.Role, [.. await userManager.GetRolesAsync(user)]);

        identity.SetScopes(scopes);
        identity.SetDestinations(GetDestinations);
        return new ClaimsPrincipal(identity);
    }

    // Every claim goes into the access token (the API authorizes on it); the identity token only
    // receives what the client asked for through the profile / roles scopes.
    private static IEnumerable<string> GetDestinations(Claim claim)
    {
        yield return Destinations.AccessToken;

        var scope = claim.Type switch
        {
            Claims.Name or Claims.Email => Scopes.Profile,
            Claims.Role => Scopes.Roles,
            _ => null,
        };

        if (scope is not null && claim.Subject is not null && claim.Subject.HasScope(scope))
        {
            yield return Destinations.IdentityToken;
        }
    }
}
