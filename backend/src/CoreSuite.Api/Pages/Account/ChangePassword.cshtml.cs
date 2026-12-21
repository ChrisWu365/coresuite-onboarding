using System.ComponentModel.DataAnnotations;
using CoreSuite.Api.Auth;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CoreSuite.Api.Pages.Account;

/// <summary>Changes the signed-in member's password (AC-32.6, AC-32.7, AC-32.8). The current session goes on; every other one ends.</summary>
[Authorize]
public sealed class ChangePasswordModel(UserManager<IdentityUser<Guid>> users, AccountPasswords passwords, IConfiguration configuration) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Enter your current password")]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Enter a new password")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [BindProperty]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    public bool Changed { get; private set; }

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

        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge(IdentityConstants.ApplicationScheme);
        }

        var result = await passwords.ChangeAsync(user, CurrentPassword, NewPassword, PublicUrl.Or(configuration, Request));
        switch (result.Outcome)
        {
            case PasswordOutcome.Done:
                Changed = true;
                break;
            case PasswordOutcome.Refused:
                foreach (var reason in result.Reasons)
                {
                    ModelState.AddModelError(nameof(NewPassword), reason);
                }

                break;
            default:
                ModelState.AddModelError(nameof(CurrentPassword), "Your current password is not correct");
                break;
        }

        return Page();
    }
}
