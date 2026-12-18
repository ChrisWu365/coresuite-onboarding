using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CoreSuite.Api.Pages.Account;

/// <summary>The signed-in member's security page. It needs the Identity sign-in cookie (the default scheme), the one the sign-in page sets.</summary>
[Authorize]
public sealed class SecurityModel(UserManager<IdentityUser<Guid>> users) : PageModel
{
    public string Email { get; private set; } = string.Empty;

    public int RecoveryCodesLeft { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge(IdentityConstants.ApplicationScheme);
        }

        // A sign-in from before the second step was required: it must be set up before anything else (AC-38.2).
        if (!user.TwoFactorEnabled)
        {
            return RedirectToPage("SetupTwoFactor");
        }

        Email = user.Email ?? user.UserName ?? string.Empty;
        RecoveryCodesLeft = await users.CountRecoveryCodesAsync(user);
        return Page();
    }
}
