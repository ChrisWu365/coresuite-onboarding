namespace CoreSuite.Modules.Identity.Security;

/// <summary>The fixed texts of the account emails (AC-32.1, AC-32.16, AC-38.10). None holds a password or a code; only the reset email holds a link that does anything.</summary>
public static class AccountEmailTexts
{
    public static AccountEmail PasswordReset(string to, string link) => new(
        AccountEmailKinds.PasswordReset,
        to,
        "Reset your CoreSuite password",
        $"""
        Someone asked to reset the password of your CoreSuite account.

        To choose a new password, open this link. It works once, for one hour:

        {link}

        If this was not you, ignore this email. Your password stays as it is.
        """);

    public static AccountEmail PasswordChanged(string to, string forgotPasswordLink) => new(
        AccountEmailKinds.PasswordChanged,
        to,
        "Your CoreSuite password was changed",
        $"""
        The password of your CoreSuite account was changed, and you were signed out on your other devices.

        If this was you, there is nothing to do.

        If it was not you, someone may have access to your account. Choose a new password now:

        {forgotPasswordLink}

        Then tell your administrator. This email does not sign you in and holds no password.
        """);

    public static AccountEmail TwoFactorMoved(string to, string forgotPasswordLink) => new(
        AccountEmailKinds.TwoFactorMoved,
        to,
        "Your CoreSuite two-factor sign-in moved to a new phone",
        $"""
        Two-factor sign-in for your CoreSuite account was moved to a new phone, and you were signed out on your other devices.

        If this was you, there is nothing to do.

        If it was not you, someone knows your password and has set up their own phone. Choose a new password now:

        {forgotPasswordLink}

        Then tell your administrator, who can reset your two-factor sign-in. This email does not sign you in and holds no code.
        """);

    /// <summary>The invitation email (AC-33.1): the company, the role and the link, which works for 7 days. The link is the only way in, so it goes to this address alone.</summary>
    public static AccountEmail MemberInvitation(string to, string companyName, string roleName, string link) => new(
        AccountEmailKinds.MemberInvitation,
        to,
        $"You are invited to join {companyName} on CoreSuite",
        $"""
        You have been invited to join {companyName} on CoreSuite as {roleName}.

        To accept, open this link. It works for 7 days:

        {link}

        You will be asked to choose a password and to set up two-factor sign-in with an authenticator app on your phone.

        If you were not expecting this invitation, ignore this email. Nothing happens unless the link is opened.
        """);
}
