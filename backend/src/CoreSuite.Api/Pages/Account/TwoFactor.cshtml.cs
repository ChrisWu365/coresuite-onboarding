using CoreSuite.Api.Auth;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Api.Pages.Account;

/// <summary>
/// The second step of every sign-in (AC-38.4 to AC-38.7): a code from the authenticator app, or a recovery code. The person has
/// passed the password step and holds only Identity's half-way cookie; a member without two-factor is sent on to set it up.
/// </summary>
[AllowAnonymous]
[EnableRateLimiting(AccountRateLimiting.SignInPolicy)]
public sealed partial class TwoFactorModel(
    TwoFactorSignInManager signIn,
    UserManager<IdentityUser<Guid>> users,
    AccountTwoFactor twoFactor,
    AccountAudit audit,
    ILogger<TwoFactorModel> logger) : PageModel
{
    // One text for a wrong code, a reused one and a recovery code that does not exist, and for a locked account: nothing to learn from it.
    public const string WrongCodeText = "That code did not work. Check your authenticator app and try again.";

    [BindProperty]
    public string Code { get; set; } = string.Empty;

    [BindProperty]
    public string RecoveryCode { get; set; } = string.Empty;

    [BindProperty]
    public bool TrustBrowser { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool UseRecovery { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>Set after a recovery code signed the person in: the page then tells how many are left.</summary>
    public int? RecoveryCodesLeft { get; private set; }

    public string ContinueUrl => Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/";

    public string SwitchHref => $"/account/two-factor?UseRecovery={(!UseRecovery).ToString().ToLowerInvariant()}" + (Url.IsLocalUrl(ReturnUrl) ? $"&ReturnUrl={Uri.EscapeDataString(ReturnUrl)}" : string.Empty);

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        return Redirected(user) is { } redirect ? redirect : Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (Redirected(user) is { } redirect)
        {
            return redirect;
        }

        var typed = UseRecovery ? RecoveryCode : Code;
        if (string.IsNullOrWhiteSpace(typed))
        {
            // Nothing was entered, so nothing is counted.
            ModelState.AddModelError(string.Empty, "Enter your code.");
            return Page();
        }

        var wasLocked = await users.IsLockedOutAsync(user!);
        var result = UseRecovery
            ? await signIn.RecoveryCodeSignInAsync(RecoveryCode, TrustBrowser)
            : await signIn.TwoFactorAuthenticatorSignInAsync(Code, isPersistent: false, rememberClient: TrustBrowser);
        if (result.Succeeded && !UseRecovery)
        {
            return LocalRedirect(ContinueUrl);
        }

        if (result.Succeeded)
        {
            await audit.RecordAsync(user!.Id, AuditAction.RecoveryCodeUsed);
            RecoveryCodesLeft = await users.CountRecoveryCodesAsync(user);
            return Page();
        }

        await twoFactor.RecordLockoutAsync(user!, wasLocked);
        LogFailedCode(HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        // The page is drawn again empty: what was typed is not echoed back, and a wrong and a reused code give the very same page.
        ModelState.Clear();
        Code = RecoveryCode = string.Empty;
        ModelState.AddModelError(string.Empty, WrongCodeText);
        return Page();
    }

    /// <summary>Back to the password step when the half-way cookie is missing or has run out; on to set-up for a member without the second step.</summary>
    private RedirectToPageResult? Redirected(IdentityUser<Guid>? user)
    {
        var returnUrl = Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : null;
        return user is null
            ? RedirectToPage("Login", new { ReturnUrl = returnUrl })
            : user.TwoFactorEnabled ? null : RedirectToPage("SetupTwoFactor", new { ReturnUrl = returnUrl });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A two-factor code was refused for a sign-in from client {ClientIp}.")]
    private partial void LogFailedCode(string clientIp);
}
