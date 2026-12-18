using System.Text;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace CoreSuite.Api.Auth;

/// <summary>
/// The password flows of the account pages (slice 32): reset by email and change while signed in. Every successful change
/// has the same follow-up: the security stamp changed with the password (so no cookie or refresh token from before works), all
/// refresh tokens are revoked, one history row is written and the account is told by email.
/// </summary>
public sealed class AccountPasswords(
    UserManager<IdentityUser<Guid>> users,
    SignInManager<IdentityUser<Guid>> signIn,
    TokenRevoker revoker,
    AccountAudit audit,
    AccountEmailChannel emails,
    ResetEmailThrottle throttle)
{
    /// <summary>
    /// Queues a reset email when the address belongs to an account and the address is under its hourly limit. Never says which,
    /// and never waits for the mail server, so the page and its time are the same for every address (AC-32.2).
    /// </summary>
    public async Task RequestResetAsync(string email, string origin)
    {
        if (!throttle.TryAcquire(email))
        {
            return;
        }

        var user = await users.FindByEmailAsync(email.Trim());
        if (user?.Email is null)
        {
            return;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        // The link carries the user id and the token, never the address: a link in a log or a Referer says nothing about whose it is.
        var link = $"{origin}/account/reset-password?userId={user.Id}&token={WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token))}";
        emails.Enqueue(AccountEmailTexts.PasswordReset(user.Email, link));
    }

    /// <summary>Checks a link without using it, so the page can refuse it before showing the form.</summary>
    public async Task<bool> IsLinkValidAsync(Guid userId, string token)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is not null
            && Decode(token) is { } decoded
            && await users.VerifyUserTokenAsync(user, users.Options.Tokens.PasswordResetTokenProvider, UserManager<IdentityUser<Guid>>.ResetPasswordTokenPurpose, decoded);
    }

    public async Task<PasswordResult> ResetAsync(Guid userId, string token, string newPassword, string origin)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || Decode(token) is not { } decoded)
        {
            return PasswordResult.InvalidLink;
        }

        // Verifies the token (one use, one hour, until the stamp changes), checks the rule and changes the password and the stamp.
        // Two requests with the same link cannot both win: the second save meets the changed concurrency stamp.
        var result = await users.ResetPasswordAsync(user, decoded, newPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(error => error.Code is nameof(IdentityErrorDescriber.InvalidToken) or nameof(IdentityErrorDescriber.ConcurrencyFailure))
                ? PasswordResult.InvalidLink
                : PasswordResult.Refused(result.Errors);
        }

        // Someone who forgot the password may well be locked out by their own attempts: the reset ends it. Two-factor is not touched.
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await FinishAsync(user, AuditAction.PasswordReset, origin);
        return PasswordResult.Done;
    }

    public async Task<PasswordResult> ChangeAsync(IdentityUser<Guid> user, string current, string newPassword, string origin)
    {
        // A wrong current password counts towards the lockout like a wrong sign-in does (AC-32.7).
        var wasLocked = await users.IsLockedOutAsync(user);
        var check = await signIn.CheckPasswordSignInAsync(user, current, lockoutOnFailure: true);
        if (!check.Succeeded)
        {
            if (check.IsLockedOut && !wasLocked)
            {
                await audit.RecordAsync(user.Id, AuditAction.AccountLocked);
            }

            return PasswordResult.WrongCurrent;
        }

        var result = await users.ChangePasswordAsync(user, current, newPassword);
        if (!result.Succeeded)
        {
            return PasswordResult.Refused(result.Errors);
        }

        // The stamp changed, so this browser's own cookie is now stale too: renew it, and the session goes on (AC-32.6).
        await signIn.RefreshSignInAsync(user);
        await FinishAsync(user, AuditAction.PasswordChanged, origin);
        return PasswordResult.Done;
    }

    private async Task FinishAsync(IdentityUser<Guid> user, AuditAction action, string origin)
    {
        // Once the password has changed, finishing is not abandoned with the request.
        await revoker.RevokeAllAsync(user.Id.ToString(), CancellationToken.None);
        await audit.RecordAsync(user.Id, action);
        if (user.Email is not null)
        {
            emails.Enqueue(AccountEmailTexts.PasswordChanged(user.Email, $"{origin}/account/forgot-password"));
        }
    }

    private static string? Decode(string token)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
