using CoreSuite.Api.Auth;
using CoreSuite.Modules.Identity.Members;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;

namespace CoreSuite.Api.Pages.Account;

public enum InvitationScreen
{
    /// <summary>No account for the address: choose a password and join.</summary>
    NewAccount,

    /// <summary>An account exists, nobody is signed in.</summary>
    SignInToAccept,

    /// <summary>Signed in with the invited address.</summary>
    Accept,

    /// <summary>Signed in with another address (403, <c>wrong_account</c>).</summary>
    WrongAccount,

    NotFound,
    Expired,
    Revoked,
    Used,
    ClosedCompany,
    Joined,
}

/// <summary>
/// The page behind the emailed invitation link (slice 33). The token is in the query, so the page carries no-store and no-referrer
/// like every account page, and it is never written to a log. A refused link never names the company (AC-33.11).
/// </summary>
[AllowAnonymous]
[EnableRateLimiting(AccountRateLimiting.InvitationPolicy)]
public sealed class InvitationModel(
    InvitationAcceptance acceptance,
    InvitationLinkLimiter linkLimiter,
    SignInManager<IdentityUser<Guid>> signIn,
    UserManager<IdentityUser<Guid>> users) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Token { get; set; } = string.Empty;

    /// <summary>Set when the person has just joined: the tenant id. The page then needs a signed-in member of it.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Joined { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Choose a password")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [BindProperty]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    public InvitationScreen Screen { get; private set; }

    public InvitationView Details { get; private set; } = new(InvitationState.NotFound);

    public string TokenQuery => $"token={Uri.EscapeDataString(Token)}";

    public string SignInUrl => $"/account/login?ReturnUrl={Uri.EscapeDataString($"/account/invitation?{TokenQuery}")}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (Joined is not null)
        {
            return await ShowJoinedAsync(ct);
        }

        Details = await acceptance.LookupAsync(Token, ct);
        return await ShowAsync();
    }

    /// <summary>A visitor with no account chooses a password.</summary>
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!linkLimiter.TryAcquire(Token))
        {
            return TooMany();
        }

        if (!ModelState.IsValid)
        {
            Details = await acceptance.LookupAsync(Token, ct);
            return await ShowAsync(keepErrors: true);
        }

        var result = await acceptance.AcceptNewAccountAsync(Token, NewPassword, ct);
        switch (result.Outcome)
        {
            case AcceptOutcome.Joined:
                // Straight on to the existing two-factor set-up, then back to "you joined" (AC-33.8).
                await signIn.PasswordSignInAsync(result.User!, NewPassword, isPersistent: false, lockoutOnFailure: false);
                return RedirectToPage("TwoFactor", new { ReturnUrl = $"/account/invitation?joined={Uri.EscapeDataString(result.View.TenantId)}" });
            case AcceptOutcome.Refused:
                foreach (var reason in PasswordResult.Refused(result.Errors ?? []).Reasons)
                {
                    ModelState.AddModelError(nameof(NewPassword), reason);
                }

                Details = result.View;
                return await ShowAsync(keepErrors: true);
            default:
                Details = result.View;
                return await ShowAsync();
        }
    }

    /// <summary>The signed-in owner of the address accepts.</summary>
    public async Task<IActionResult> OnPostAcceptAsync(CancellationToken ct)
    {
        if (!linkLimiter.TryAcquire(Token))
        {
            return TooMany();
        }

        var user = User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(User) : null;
        if (user is null)
        {
            return Redirect(SignInUrl);
        }

        var result = await acceptance.AcceptExistingAsync(Token, user, ct);
        Details = result.View;
        return result.Outcome == AcceptOutcome.Joined
            ? RedirectToPage(null, new { Joined = result.View.TenantId })
            : await ShowAsync();
    }

    public async Task<IActionResult> OnPostSignOutAsync()
    {
        await signIn.SignOutAsync();
        return Redirect($"/account/invitation?{TokenQuery}");
    }

    // The answer for an invitation as it stands now, with the status each screen has.
    private async Task<IActionResult> ShowAsync(bool keepErrors = false)
    {
        if (!keepErrors)
        {
            ModelState.Clear();
        }

        switch (Details.State)
        {
            case InvitationState.NotFound:
                return Show(InvitationScreen.NotFound, StatusCodes.Status404NotFound);
            case InvitationState.Gone:
                return Show(Details.Gone switch { GoneReason.Expired => InvitationScreen.Expired, GoneReason.Revoked => InvitationScreen.Revoked, _ => InvitationScreen.Used }, StatusCodes.Status403Forbidden);
            case InvitationState.ClosedCompany:
                return Show(InvitationScreen.ClosedCompany, StatusCodes.Status403Forbidden);
        }

        if (User.Identity?.IsAuthenticated != true)
        {
            return Show(Details.AccountExists ? InvitationScreen.SignInToAccept : InvitationScreen.NewAccount, StatusCodes.Status200OK);
        }

        var user = await users.GetUserAsync(User);
        return user?.Email is { } email && TenantInvitation.Normalize(email) == TenantInvitation.Normalize(Details.Email)
            ? Show(InvitationScreen.Accept, StatusCodes.Status200OK)
            : Show(InvitationScreen.WrongAccount, StatusCodes.Status403Forbidden);
    }

    private async Task<IActionResult> ShowJoinedAsync(CancellationToken ct)
    {
        var user = User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(User) : null;
        var name = user is null || Joined is null ? null : await acceptance.JoinedAsync(user.Id, Joined, ct);
        if (name is null)
        {
            return Show(InvitationScreen.NotFound, StatusCodes.Status404NotFound);
        }

        Details = new InvitationView(InvitationState.Open, null, Joined!, name);
        return Show(InvitationScreen.Joined, StatusCodes.Status200OK);
    }

    // The same readable page as the address limit (AC-33.14): a person is looking at it.
    private ContentResult TooMany()
    {
        Response.Headers.RetryAfter = "60";
        return new ContentResult { StatusCode = StatusCodes.Status429TooManyRequests, ContentType = "text/html; charset=utf-8", Content = AccountStyle.TooManyAttemptsPage };
    }

    private PageResult Show(InvitationScreen screen, int status)
    {
        Screen = screen;
        Response.StatusCode = status;
        return Page();
    }
}
