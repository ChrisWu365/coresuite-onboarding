using System.ComponentModel.DataAnnotations;
using CoreSuite.Api.Auth;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Api.Pages.Account;

/// <summary>Asks for a reset link. Whatever the address, the answer is the same page (AC-32.1, AC-32.2).</summary>
[AllowAnonymous]
[EnableRateLimiting(AccountRateLimiting.ResetPolicy)]
public sealed class ForgotPasswordModel(AccountPasswords passwords, IConfiguration configuration) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Enter your email address.")]
    public string Email { get; set; } = string.Empty;

    public bool Sent { get; private set; }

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

        await passwords.RequestResetAsync(Email, PublicUrl.Or(configuration, Request));
        Sent = true;
        return Page();
    }
}
