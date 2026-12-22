using OpenIddict.Abstractions;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>Revokes everything a user can still redeem, so a refresh token outlives neither sign-out nor the session.</summary>
public sealed class TokenRevoker(IOpenIddictTokenManager tokens, IOpenIddictAuthorizationManager authorizations)
{
    public async Task RevokeAllAsync(string subject, CancellationToken ct)
    {
        // Materialized first: revoking while the query reader is open would share one connection.
        var tokenList = new List<object>();
        await foreach (var token in tokens.FindBySubjectAsync(subject, ct))
        {
            tokenList.Add(token);
        }

        var authorizationList = new List<object>();
        await foreach (var authorization in authorizations.FindBySubjectAsync(subject, ct))
        {
            authorizationList.Add(authorization);
        }

        foreach (var token in tokenList)
        {
            await tokens.TryRevokeAsync(token, ct);
        }

        foreach (var authorization in authorizationList)
        {
            await authorizations.TryRevokeAsync(authorization, ct);
        }
    }
}
