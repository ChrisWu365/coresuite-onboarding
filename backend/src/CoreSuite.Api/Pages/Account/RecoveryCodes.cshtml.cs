using CoreSuite.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Api.Pages.Account;

/// <summary>Makes 10 new recovery codes (AC-38.6, AC-38.9): after the password and a code or recovery code, shown once; the old ones end.</summary>
[Authorize]
[EnableRateLimiting(AccountRateLimiting.SignInPolicy)]
public sealed class RecoveryCodesModel(UserManager<IdentityUser<Guid>> users, AccountTwoFactor twoFactor) : PageModel
{
    [BindProperty]
    public string Password { get; set; } = string.Empty;

    [BindProperty]
    public string Code { get; set; } = string.Empty;

    /// <summary>Set once the person is confirmed: the new codes, in this response only.</summary>
    public IReadOnlyList<string>? Codes { get; private set; }

    public async Task<IActionResult> OnGetAsync() => await SignedInAsync() is { } ? Page() : Challenge(IdentityConstants.ApplicationScheme);

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await SignedInAsync();
        if (user is null)
        {
            return Challenge(IdentityConstants.ApplicationScheme);
        }

        // A blank field is not an attempt: nothing is counted.
        if (string.IsNullOrWhiteSpace(Password) || string.IsNullOrWhiteSpace(Code) || !await twoFactor.ConfirmAsync(user, Password, Code))
        {
            ModelState.Clear();
            ModelState.AddModelError(string.Empty, MoveTwoFactorModel.ConfirmFailedText);
            Password = Code = string.Empty;
            return Page();
        }

        Codes = [.. (await twoFactor.RenewCodesAsync(user)).Select(AccountTwoFactor.Format)];
        return Page();
    }

    private async Task<IdentityUser<Guid>?> SignedInAsync() => await users.GetUserAsync(User) is { TwoFactorEnabled: true } user ? user : null;
}
