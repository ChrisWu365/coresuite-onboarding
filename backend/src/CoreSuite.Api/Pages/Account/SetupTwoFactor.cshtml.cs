using CoreSuite.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using CoreSuite.Modules.Identity.Security;

namespace CoreSuite.Api.Pages.Account;

/// <summary>
/// Sets up two-factor sign-in (AC-38.1, AC-38.2): the way in for a member who has none. The person comes with the password step's
/// half-way cookie, or with an old sign-in from before the step was required. A member who has it already is sent away: this page
/// can never replace a working key for someone who only knows the password.
/// </summary>
[AllowAnonymous]
[EnableRateLimiting(AccountRateLimiting.SignInPolicy)]
public sealed class SetupTwoFactorModel(
    TwoFactorSignInManager signIn,
    UserManager<IdentityUser<Guid>> users,
    AccountTwoFactor twoFactor,
    AuthenticatorCodes codes,
    SetupKeys keys) : PageModel
{
    [BindProperty]
    public string SealedKey { get; set; } = string.Empty;

    [BindProperty]
    public string Code { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>Set once two-factor is on: the recovery codes, shown in this response only.</summary>
    public IReadOnlyList<string>? Codes { get; private set; }

    public bool Expired { get; private set; }

    public SetupKeyView KeyView { get; private set; } = new(string.Empty, string.Empty, string.Empty);

    public string ContinueUrl => Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/";

    public async Task<IActionResult> OnGetAsync()
    {
        var (user, pending) = await FindUserAsync();
        if (Redirected(user, pending) is { } redirect)
        {
            return redirect;
        }

        Show(user!, keys.NewKey());
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var (user, pending) = await FindUserAsync();
        if (Redirected(user, pending) is { } redirect)
        {
            return redirect;
        }

        var key = keys.Open(SetupKeys.SetupPurpose, user!.Id, SealedKey);
        if (key is null)
        {
            // Expired, altered or not ours: start again with a new key, which the person has not yet scanned.
            Expired = true;
            ModelState.Clear();
            Show(user, keys.NewKey());
            return Page();
        }

        var step = codes.FindStep(key, Code);
        if (step is null)
        {
            // Not counted towards a lockout: the code is checked against a key that exists nowhere but on this page.
            ModelState.Clear();
            ModelState.AddModelError(nameof(Code), TwoFactorModel.WrongCodeText);
            Code = string.Empty;
            Show(user, key, SealedKey);
            return Page();
        }

        Codes = (await twoFactor.EnableAsync(user, key, step.Value))?.Select(AccountTwoFactor.Format).ToList();
        return Codes is null ? RedirectToPage(pending ? "TwoFactor" : "Security", new { ReturnUrl = Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : null }) : Page();
    }

    private void Show(IdentityUser<Guid> user, string key, string? sealedKey = null)
    {
        SealedKey = sealedKey ?? keys.Seal(SetupKeys.SetupPurpose, user.Id, key);
        ModelState.Remove(nameof(SealedKey));
        KeyView = new SetupKeyView(QrSvg.Render(SetupKeys.OtpAuthUri(user.Email ?? user.UserName ?? string.Empty, key)), SetupKeys.Group(key), string.Empty);
    }

    // The half-way cookie of the password step first: it is the most recent thing the person did.
    private async Task<(IdentityUser<Guid>? User, bool Pending)> FindUserAsync()
    {
        if (await signIn.GetTwoFactorAuthenticationUserAsync() is { } pending)
        {
            return (pending, true);
        }

        return (User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(User) : null, false);
    }

    private RedirectToPageResult? Redirected(IdentityUser<Guid>? user, bool pending) => user switch
    {
        null => RedirectToPage("Login", new { ReturnUrl = Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : null }),
        { TwoFactorEnabled: true } => RedirectToPage(pending ? "TwoFactor" : "Security", new { ReturnUrl = Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : null }),
        _ => null,
    };
}
