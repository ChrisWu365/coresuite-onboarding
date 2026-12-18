namespace CoreSuite.Api.Pages.Account;

public static class PasswordRule
{
    /// <summary>Shown before the first attempt (AC-32.8). The rule itself is in <c>AccountPasswordValidator</c> and <c>Password.RequiredLength</c>.</summary>
    public const string Text = "At least 8 characters. Avoid common passwords and your email address.";
}
