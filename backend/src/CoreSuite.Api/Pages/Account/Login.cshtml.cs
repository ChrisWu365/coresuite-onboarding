using System.ComponentModel.DataAnnotations;
using CoreSuite.Api.Auth;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Api.Pages.Account;

[AllowAnonymous]
[EnableRateLimiting(AccountRateLimiting.SignInPolicy)]
public sealed partial class LoginModel(
    SignInManager<IdentityUser<Guid>> signInManager,
    UserManager<IdentityUser<Guid>> userManager,
    AccountAudit audit,
    ILogger<LoginModel> logger) : PageModel
{
    [BindProperty]
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [BindProperty]
    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public void OnGet()
    {
        // Renders the empty form.
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Asked before the attempt: only an attempt that causes the lockout is a history row, not the ones made during it (AC-32.12).
        var user = await userManager.FindByNameAsync(Email);
        var wasLocked = user is not null && await userManager.IsLockedOutAsync(user);

        // Session cookie only; repeated failures lock the account (Identity defaults) to slow down guessing.
        var result = await signInManager.PasswordSignInAsync(Email, Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            // Only ever redirect to a path on this site (open-redirect protection).
            return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
        }

        if (result.RequiresTwoFactor)
        {
            // The password alone signs nobody in (AC-38.4): the second step comes next, or the set-up for a member without one.
            return RedirectToPage("TwoFactor", new { ReturnUrl = Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : null });
        }

        if (result.IsLockedOut)
        {
            LogLockedOut();
            if (user is not null && !wasLocked)
            {
                await audit.RecordAsync(user.Id, AuditAction.AccountLocked);
            }
        }

        // The address only, never the email entered: it may be a real person's, and a typo of one is still personal data.
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        LogFailedSignIn(clientIp);

        // One message for every failure, so the page never reveals whether an account exists or is locked.
        ModelState.AddModelError(string.Empty, "Invalid email or password.");
        return Page();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A sign-in failed from client {ClientIp}.")]
    private partial void LogFailedSignIn(string clientIp);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A sign-in attempt was rejected because the account is locked out.")]
    private partial void LogLockedOut();
}
