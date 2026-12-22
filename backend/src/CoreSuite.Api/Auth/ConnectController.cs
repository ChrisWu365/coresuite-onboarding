using System.Security.Claims;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Api.Auth;

/// <summary>OAuth2 / OIDC endpoints. OpenIddict validates each request before it reaches these actions.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class ConnectController(TokenPrincipalFactory principals, TokenRevoker revoker) : ControllerBase
{
    private const string ServerScheme = OpenIddictServerAspNetCoreDefaults.AuthenticationScheme;

    [HttpGet("~/connect/authorize")]
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        var cookie = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var userId = cookie.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var principal = await principals.CreateAsync(userId, request.GetScopes());

        // Not signed in (or no longer allowed to): send the browser to the login page and back here afterwards.
        return principal is null
            ? Challenge(new AuthenticationProperties { RedirectUri = Request.Path + Request.QueryString }, IdentityConstants.ApplicationScheme)
            : SignIn(principal, ServerScheme);
    }

    [HttpPost("~/connect/token")]
    public async Task<IActionResult> Token()
    {
        // The principal stored in the authorization code or refresh token being redeemed.
        var grant = await HttpContext.AuthenticateAsync(ServerScheme);

        // Rebuilt from the database so role changes and lockouts apply on the next refresh, and refused when the security stamp
        // it carries is no longer the user's (a password change or reset since it was issued).
        var principal = grant.Principal is null ? null : await principals.CreateFromGrantAsync(grant.Principal);

        return principal is null ? Forbid(InvalidGrant(), ServerScheme) : SignIn(principal, ServerScheme);
    }

    [HttpGet("~/connect/logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        // Tokens are revoked only for the subject of an id_token_hint that OpenIddict validated. The login cookie
        // alone must not trigger revocation: any site could navigate the browser here (logout CSRF) and kill the
        // user's refresh tokens, whereas an attacker cannot obtain the victim's id_token. Without a valid hint the
        // cookie is still cleared, there is just nothing to revoke.
        var hint = await HttpContext.AuthenticateAsync(ServerScheme);
        var subject = hint.Principal?.GetClaim(Claims.Subject);
        if (subject is not null)
        {
            await revoker.RevokeAllAsync(subject, ct);
        }

        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);

        // OpenIddict redirects to the validated post_logout_redirect_uri, or to "/" when none was sent.
        return SignOut(new AuthenticationProperties { RedirectUri = "/" }, ServerScheme);
    }

    private static AuthenticationProperties InvalidGrant() => new(new Dictionary<string, string?>
    {
        [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.InvalidGrant,
        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "The user is no longer allowed to sign in.",
    });
}
