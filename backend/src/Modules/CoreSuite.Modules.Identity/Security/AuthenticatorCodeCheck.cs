using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// A new code of the authenticator app that confirms a dangerous step (data export, deletion of a company), checked like the
/// sign-in does: once per code, wrong ones count towards the lock, and a right code does not open a locked account (AC-51.2).
/// </summary>
public sealed class AuthenticatorCodeCheck(UserManager<IdentityUser<Guid>> users, AccountAudit audit)
{
    public async Task<ExportCodeResult> CheckAsync(IdentityUser<Guid> user, string code)
    {
        if (await users.IsLockedOutAsync(user))
        {
            return ExportCodeResult.Locked;
        }

        if (await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            await users.ResetAccessFailedCountAsync(user);
            return ExportCodeResult.Confirmed;
        }

        await users.AccessFailedAsync(user);
        if (await users.IsLockedOutAsync(user))
        {
            await audit.RecordAsync(user.Id, AuditAction.AccountLocked);
        }

        return ExportCodeResult.WrongCode;
    }
}
