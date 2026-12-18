using Microsoft.AspNetCore.Identity;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// The rules Identity's own validator has no option for (AC-32.8): a password may not be the account's email address
/// (or user name) and may not be on the list of common passwords. The length comes from <c>Password.RequiredLength</c>.
/// Existing passwords are never checked again: this runs only when a password is set.
/// </summary>
public sealed class AccountPasswordValidator : IPasswordValidator<IdentityUser<Guid>>
{
    public const string TooCommonCode = "PasswordTooCommon";

    public const string IsEmailCode = "PasswordIsEmail";

    public const string TooCommonMessage = "This password is too common";

    public const string IsEmailMessage = "Your password cannot be your email address";

    public Task<IdentityResult> ValidateAsync(UserManager<IdentityUser<Guid>> manager, IdentityUser<Guid> user, string? password)
    {
        var errors = new List<IdentityError>();
        if (!string.IsNullOrEmpty(password))
        {
            if (string.Equals(password, user.Email, StringComparison.OrdinalIgnoreCase)
                || string.Equals(password, user.UserName, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(new IdentityError { Code = IsEmailCode, Description = IsEmailMessage });
            }

            if (CommonPasswords.Contains(password))
            {
                errors.Add(new IdentityError { Code = TooCommonCode, Description = TooCommonMessage });
            }
        }

        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. errors]));
    }
}
