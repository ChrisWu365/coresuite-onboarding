using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// The user store with the two secrets of two-factor sign-in kept the way slice 32 requires (AC-38.12). The authenticator key is
/// encrypted with the application's field key and bound to its user, so it is unreadable in a copy of the database and cannot be
/// moved to another account's row. Recovery codes are stored only as keyed hashes (HMAC-SHA-256 under the field key, over the user and the code): they are short, so a plain hash would be reversed in minutes. Both stay in Identity's own token rows
/// (<c>[AspNetUserStore]</c>, <c>AuthenticatorKey</c>, <c>RecoveryCodes</c>), which <c>deploy/reset-two-factor.sql</c> deletes.
/// Redeeming a code is a read-modify-write that <c>UserManager</c> saves together with the user's concurrency stamp: of two
/// requests redeeming one code, the second save finds the stamp changed and fails.
/// </summary>
public sealed class ProtectedUserStore(IdentityDbContext context, IFieldProtector protector, IdentityErrorDescriber? describer = null)
    : UserStore<IdentityUser<Guid>, IdentityRole<Guid>, IdentityDbContext, Guid>(context, describer)
{
    public override Task SetAuthenticatorKeyAsync(IdentityUser<Guid> user, string key, CancellationToken cancellationToken) =>
        base.SetAuthenticatorKeyAsync(user, protector.Protect(key, KeyContext(user)), cancellationToken);

    public override async Task<string?> GetAuthenticatorKeyAsync(IdentityUser<Guid> user, CancellationToken cancellationToken)
    {
        var stored = await base.GetAuthenticatorKeyAsync(user, cancellationToken);
        return stored is null ? null : protector.Unprotect(stored, KeyContext(user));
    }

    public override Task ReplaceCodesAsync(IdentityUser<Guid> user, IEnumerable<string> recoveryCodes, CancellationToken cancellationToken) =>
        base.ReplaceCodesAsync(user, recoveryCodes.Select(code => Hash(user, code)), cancellationToken);

    /// <summary>
    /// Not Identity's version: that one saves the remaining codes through <see cref="ReplaceCodesAsync"/>, which would hash the hashes.
    /// The list is read, the one hash removed and the rest written back as they are.
    /// </summary>
    public override async Task<bool> RedeemCodeAsync(IdentityUser<Guid> user, string code, CancellationToken cancellationToken)
    {
        var hash = Hash(user, code);
        var stored = await GetTokenAsync(user, TokenProvider, RecoveryCodesName, cancellationToken) ?? string.Empty;
        var hashes = stored.Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (!hashes.Contains(hash, StringComparer.Ordinal))
        {
            return false;
        }

        await SetTokenAsync(user, TokenProvider, RecoveryCodesName, string.Join(';', hashes.Where(other => other != hash)), cancellationToken);
        return true;
    }

    // Identity's own names for its token rows, kept so that deploy/reset-two-factor.sql finds them.
    private const string TokenProvider = "[AspNetUserStore]";

    private const string RecoveryCodesName = "RecoveryCodes";

    private static string KeyContext(IdentityUser<Guid> user) => $"identity.authenticator-key.{user.Id}";

    /// <summary>
    /// People type a code in groups and in capitals, so those differences are not part of it. The user is part of the input, so one
    /// code gives a different value for every account. The keyed fingerprint is the field protector's own: no new secret exists.
    /// </summary>
    private string Hash(IdentityUser<Guid> user, string code)
    {
        var normalized = code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        return protector.Fingerprint($"{user.Id}|{normalized}", "identity.recovery-code");
    }
}
