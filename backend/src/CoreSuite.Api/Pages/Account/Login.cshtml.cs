using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CoreSuite.Api.Pages.Account;

[AllowAnonymous]
public sealed partial class LoginModel(SignInManager<IdentityUser<Guid>> signInManager, ILogger<LoginModel> logger) : PageModel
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

        // Session cookie only; repeated failures lock the account (Identity defaults) to slow down guessing.
        var result = await signInManager.PasswordSignInAsync(Email, Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            // Only ever redirect to a path on this site (open-redirect protection).
            return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
        }

        if (result.IsLockedOut)
        {
            LogLockedOut();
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
