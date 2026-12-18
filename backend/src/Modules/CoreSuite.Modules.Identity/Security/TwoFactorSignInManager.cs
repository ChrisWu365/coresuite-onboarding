using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// The sign-in manager of an application where every member uses two-factor sign-in and nobody can switch it off. The rule is in
/// <see cref="IsTwoFactorEnabledAsync"/> and nowhere else: a password alone never signs anybody in. A member who has not set it up
/// yet is sent from the code page to the set-up page, which is the only way in (AC-38.2).
/// </summary>
public sealed class TwoFactorSignInManager(
    UserManager<IdentityUser<Guid>> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<IdentityUser<Guid>> claimsFactory,
    IOptions<IdentityOptions> options,
    ILogger<SignInManager<IdentityUser<Guid>>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<IdentityUser<Guid>> confirmation)
    : SignInManager<IdentityUser<Guid>>(userManager, contextAccessor, claimsFactory, options, logger, schemes, confirmation)
{
    private const string StampClaim = "coresuite:password-step-stamp";

    public override Task<bool> IsTwoFactorEnabledAsync(IdentityUser<Guid> user) => Task.FromResult(true);

    /// <summary>
    /// The password step, then the half-way cookie again with the account's security stamp in it. Identity's cookie names only the user,
    /// so a password that was replaced during the 15 minutes (a reset after a leak) would still lead to a sign-in.
    /// </summary>
    public override async Task<SignInResult> PasswordSignInAsync(IdentityUser<Guid> user, string password, bool isPersistent, bool lockoutOnFailure)
    {
        var result = await base.PasswordSignInAsync(user, password, isPersistent, lockoutOnFailure);
        if (result.RequiresTwoFactor)
        {
            var identity = new ClaimsIdentity(IdentityConstants.TwoFactorUserIdScheme);
            identity.AddClaim(new Claim(ClaimTypes.Name, user.Id.ToString()));
            identity.AddClaim(new Claim(StampClaim, await UserManager.GetSecurityStampAsync(user)));
            await Context.SignInAsync(IdentityConstants.TwoFactorUserIdScheme, new ClaimsPrincipal(identity));
        }

        return result;
    }

    /// <summary>
    /// The user of the half-way cookie, or nobody when the cookie is missing, has run out, or was made before the account's security
    /// stamp last changed (password reset or change, set-up, move, the reset script). Every page of the second step asks only this.
    /// </summary>
    public override async Task<IdentityUser<Guid>?> GetTwoFactorAuthenticationUserAsync()
    {
        var user = await base.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            return null;
        }

        var cookie = await Context.AuthenticateAsync(IdentityConstants.TwoFactorUserIdScheme);
        return cookie.Principal?.FindFirstValue(StampClaim) == await UserManager.GetSecurityStampAsync(user) ? user : null;
    }

    /// <summary>A trusted browser counts only for an account that has the second step: after a reset or a stamp change the cookie is worth nothing.</summary>
    public override async Task<bool> IsTwoFactorClientRememberedAsync(IdentityUser<Guid> user) =>
        user.TwoFactorEnabled && await base.IsTwoFactorClientRememberedAsync(user);

    /// <summary>
    /// Identity's own version neither checks the lockout nor counts a wrong code, so a recovery code could be guessed without limit
    /// (AC-38.5). This one does both, and signs in like the code page does, with the same trust choice.
    /// </summary>
    public async Task<SignInResult> RecoveryCodeSignInAsync(string recoveryCode, bool rememberClient)
    {
        var user = await GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            return SignInResult.Failed;
        }

        if (await PreSignInCheck(user) is { } refused)
        {
            return refused;
        }

        if (!(await UserManager.RedeemTwoFactorRecoveryCodeAsync(user, recoveryCode)).Succeeded)
        {
            await UserManager.AccessFailedAsync(user);
            return SignInResult.Failed;
        }

        await ResetLockout(user);
        if (rememberClient)
        {
            await RememberTwoFactorClientAsync(user);
        }

        await Context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        await SignInAsync(user, isPersistent: false);
        return SignInResult.Success;
    }

    public override Task<SignInResult> TwoFactorRecoveryCodeSignInAsync(string recoveryCode) => RecoveryCodeSignInAsync(recoveryCode, rememberClient: false);
}
