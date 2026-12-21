using CoreSuite.Api.Auth;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Api.Pages.Account;

public enum MoveStage
{
    Confirm,
    NewPhone,
    Done,
}

/// <summary>
/// Moves two-factor sign-in to a new phone (AC-38.9, AC-38.10). First the password and a current code or recovery code; only then is
/// a new key made, and it replaces the old one after a code from it. Until then the old phone keeps working.
/// </summary>
[Authorize]
[EnableRateLimiting(AccountRateLimiting.SignInPolicy)]
public sealed class MoveTwoFactorModel(
    UserManager<IdentityUser<Guid>> users,
    AccountTwoFactor twoFactor,
    AuthenticatorCodes codes,
    SetupKeys keys,
    IConfiguration configuration) : PageModel
{
    public const string ConfirmFailedText = "That password or code did not work. Try again.";

    [BindProperty]
    public string Password { get; set; } = string.Empty;

    [BindProperty]
    public string Code { get; set; } = string.Empty;

    [BindProperty]
    public string SealedKey { get; set; } = string.Empty;

    public MoveStage Stage { get; private set; }

    public SetupKeyView KeyView { get; private set; } = new(string.Empty, string.Empty, " in the app on your new phone");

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
            return Refused(ConfirmFailedText);
        }

        ModelState.Clear();
        ShowNewKey(user, keys.NewKey());
        return Page();
    }

    public async Task<IActionResult> OnPostMoveAsync()
    {
        var user = await SignedInAsync();
        if (user is null)
        {
            return Challenge(IdentityConstants.ApplicationScheme);
        }

        // The sealed field exists only because the password and a code were just accepted; without a valid one the person starts again.
        var key = keys.Open(SetupKeys.MovePurpose, user.Id, SealedKey);
        if (key is null)
        {
            return Refused("That took too long. Confirm it is you again.");
        }

        if (codes.FindStep(key, Code) is not { } step)
        {
            ModelState.Clear();
            ModelState.AddModelError(nameof(Code), TwoFactorModel.WrongCodeText);
            Code = string.Empty;
            ShowNewKey(user, key, SealedKey);
            return Page();
        }

        await twoFactor.MoveAsync(user, key, step, PublicUrl.Or(configuration, Request));
        Stage = MoveStage.Done;
        return Page();
    }

    private PageResult Refused(string message)
    {
        ModelState.Clear();
        ModelState.AddModelError(string.Empty, message);
        Password = Code = string.Empty;
        Stage = MoveStage.Confirm;
        return Page();
    }

    private void ShowNewKey(IdentityUser<Guid> user, string key, string? sealedKey = null)
    {
        Stage = MoveStage.NewPhone;
        SealedKey = sealedKey ?? keys.Seal(SetupKeys.MovePurpose, user.Id, key);
        KeyView = KeyView with { Svg = QrSvg.Render(SetupKeys.OtpAuthUri(user.Email ?? user.UserName ?? string.Empty, key)), GroupedKey = SetupKeys.Group(key) };
    }

    // Both change pages are for a member who has two-factor; one who has not (an old sign-in) must set it up first.
    private async Task<IdentityUser<Guid>?> SignedInAsync() => await users.GetUserAsync(User) is { TwoFactorEnabled: true } user ? user : null;
}
