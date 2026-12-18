using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace CoreSuite.Api.Auth;

/// <summary>
/// The two-factor flows of the account pages (slice 32): switching it on, moving it to a new phone, making new recovery codes and
/// the confirmation those two changes need. Switching on and moving have the same follow-up as a password change: the security
/// stamp changed (so every other session, refresh token and trusted browser ends), the user's tokens are revoked, one history row is
/// written, and this browser gets a fresh sign-in. Nothing here switches two-factor off: there is no such operation (AC-38.9).
/// </summary>
public sealed class AccountTwoFactor(
    UserManager<IdentityUser<Guid>> users,
    TwoFactorSignInManager signIn,
    ProtectedUserStore store,
    AuthenticatorCodes codes,
    IdentityDbContext db,
    TokenRevoker revoker,
    AccountAudit audit,
    AccountEmailChannel emails)
{
    public const int RecoveryCodeCount = 10;

    /// <summary>A recovery code as shown: two groups of four, as the prototype has them. Typing it with or without the dash works.</summary>
    public static string Format(string code) => code.Length == 8 ? $"{code[..4]}-{code[4..]}" : code;

    /// <summary>
    /// Stores the key the user has just proved with a code, turns two-factor on, makes the recovery codes and signs the user in fully.
    /// Returns the codes (shown once), or <c>null</c> when the account has it already: set-up must never replace a working key for
    /// someone who has only given the password. Everything is stored together or not at all.
    /// </summary>
    public async Task<IReadOnlyList<string>?> EnableAsync(IdentityUser<Guid> user, string key, long step)
    {
        if (user.TwoFactorEnabled)
        {
            return null;
        }

        IReadOnlyList<string>? recoveryCodes;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            // The first save checks the user's concurrency stamp: of two set-ups racing, only one gets this far.
            if (!(await users.SetTwoFactorEnabledAsync(user, true)).Succeeded)
            {
                return null;
            }

            await store.SetAuthenticatorKeyAsync(user, key, CancellationToken.None);
            await codes.SetStepAsync(user.Id, step);
            recoveryCodes = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount))?.ToList();
            await transaction.CommitAsync(CancellationToken.None);
        }

        await revoker.RevokeAllAsync(user.Id.ToString(), CancellationToken.None);
        await audit.RecordAsync(user.Id, AuditAction.TwoFactorEnabled);
        // Fully signed in now, whether the member came with the password step's half-way cookie or with an old sign-in.
        await signIn.Context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        await signIn.SignInAsync(user, isPersistent: false);
        return recoveryCodes;
    }

    /// <summary>Replaces the key by the one the user has just proved. The recovery codes stay as they are (AC-38.10).</summary>
    public async Task MoveAsync(IdentityUser<Guid> user, string key, long step, string origin)
    {
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await store.SetAuthenticatorKeyAsync(user, key, CancellationToken.None);
            Assert(await users.UpdateSecurityStampAsync(user));
            await codes.SetStepAsync(user.Id, step);
            await transaction.CommitAsync(CancellationToken.None);
        }

        await revoker.RevokeAllAsync(user.Id.ToString(), CancellationToken.None);
        await audit.RecordAsync(user.Id, AuditAction.TwoFactorMoved);
        if (user.Email is not null)
        {
            emails.Enqueue(AccountEmailTexts.TwoFactorMoved(user.Email, $"{origin}/account/forgot-password"));
        }

        await signIn.RefreshSignInAsync(user);
    }

    /// <summary>Ten new recovery codes; the old ones end with the same save (AC-38.6).</summary>
    public async Task<IReadOnlyList<string>> RenewCodesAsync(IdentityUser<Guid> user)
    {
        var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount) ?? throw new InvalidOperationException("The user store cannot make recovery codes.");
        await audit.RecordAsync(user.Id, AuditAction.RecoveryCodesRenewed);
        return [.. recoveryCodes];
    }

    /// <summary>
    /// The check a change needs (AC-38.9): the password and a current code or a recovery code. A wrong password, a wrong or reused
    /// code and a recovery code that does not exist each count towards the lockout, like a wrong sign-in (AC-32.7, AC-38.5), and the
    /// attempt that causes it is a history row.
    /// </summary>
    public async Task<bool> ConfirmAsync(IdentityUser<Guid> user, string password, string codeOrRecoveryCode)
    {
        var wasLocked = await users.IsLockedOutAsync(user);
        var check = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        var confirmed = check.Succeeded && await VerifyAsync(user, codeOrRecoveryCode);
        if (confirmed)
        {
            await users.ResetAccessFailedCountAsync(user);
            return true;
        }

        if (check.Succeeded)
        {
            await users.AccessFailedAsync(user);
        }

        await RecordLockoutAsync(user, wasLocked);
        return false;
    }

    /// <summary>Writes the lockout row when the failure just now caused it; attempts during a lockout are not new lockouts (AC-32.12).</summary>
    public async Task RecordLockoutAsync(IdentityUser<Guid> user, bool wasLocked)
    {
        if (!wasLocked && await users.IsLockedOutAsync(user))
        {
            await audit.RecordAsync(user.Id, AuditAction.AccountLocked);
        }
    }

    private async Task<bool> VerifyAsync(IdentityUser<Guid> user, string input)
    {
        var typed = input.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        if (typed.Length == Totp.Digits && typed.All(char.IsAsciiDigit))
        {
            return await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, typed);
        }

        // Anything else is taken for a recovery code; the six-digit shape is the only difference between the two.
        if (typed.Length > 0 && (await users.RedeemTwoFactorRecoveryCodeAsync(user, typed)).Succeeded)
        {
            await audit.RecordAsync(user.Id, AuditAction.RecoveryCodeUsed);
            return true;
        }

        return false;
    }

    private static void Assert(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("The security stamp could not be changed.");
        }
    }
}
