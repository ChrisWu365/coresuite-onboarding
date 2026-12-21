using System.ComponentModel.DataAnnotations;
using CoreSuite.Api.Auth;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CoreSuite.Api.Pages.Account;

public enum ResetView
{
    Form,
    Invalid,
    Done,
}

/// <summary>Chooses a new password from an emailed link (AC-32.3, AC-32.4, AC-32.8). The link carries the user id and the token, never the address.</summary>
[AllowAnonymous]
public sealed class ResetPasswordModel(AccountPasswords passwords, IConfiguration configuration) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public Guid UserId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string Token { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Enter a new password")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [BindProperty]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    public ResetView View { get; private set; }

    public async Task OnGetAsync()
    {
        // The form is shown only for a link that would work, so a spent link is told so before the person types anything.
        View = await passwords.IsLinkValidAsync(UserId, Token) ? ResetView.Form : ResetView.Invalid;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await passwords.ResetAsync(UserId, Token, NewPassword, PublicUrl.Or(configuration, Request));
        switch (result.Outcome)
        {
            case PasswordOutcome.Done:
                View = ResetView.Done;
                break;
            case PasswordOutcome.Refused:
                foreach (var reason in result.Reasons)
                {
                    ModelState.AddModelError(nameof(NewPassword), reason);
                }

                break;
            default:
                View = ResetView.Invalid;
                break;
        }

        return Page();
    }
}
