using System.Globalization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>The fixed texts of the account emails (AC-32.1, AC-32.16, AC-38.10). None holds a password or a code; only the reset email holds a link that does anything.</summary>
public static partial class AccountEmailTexts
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

    /// <summary>
    /// Tells a current Owner that the platform administrator invited another Owner (AC-34.18). It names the company and the invited address, never the
    /// reason or the link, and points to the Members page, where an Owner can revoke the invitation.
    /// </summary>
    public static AccountEmail OwnerReplacementInvited(string to, string companyName, string invitedEmail) => new(
        AccountEmailKinds.OwnerReplacementInvited,
        to,
        $"A new Owner was invited to {companyName} on CoreSuite",
        $"""
        The CoreSuite platform administrator has invited {invitedEmail} to join {companyName} as an Owner.

        You are receiving this because you are an Owner of {companyName}. Your own access and that of the other Owners has not changed.

        If you do not expect this person, open the Members page of {companyName} in CoreSuite and revoke the invitation there. The invitation does nothing until its link is opened.
        """);

    /// <summary>Tells an Owner that an export of the company's data started (AC-51.15). No link and no data.</summary>
    public static AccountEmail DataExportStarted(string to, string companyName, string requestedBy, DateTimeOffset at) => new(
        AccountEmailKinds.DataExportStarted,
        to,
        $"The data of {companyName} is being exported from CoreSuite",
        $"""
        {requestedBy} started an export of all data and files of {companyName} on {NzCalendar.DateAndTime(at)} (New Zealand time).

        You are receiving this because you are an Owner of {companyName}. If you do not expect this export, open the Members page of {companyName} in CoreSuite and check who has access.

        This email holds no link and no data.
        """);

    /// <summary>Tells a user that a platform administrator reset their second sign-in step (AC-34.24). No link and no code: they sign in with their password and set it up again.</summary>
    public static AccountEmail TwoFactorReset(string to) => new(
        AccountEmailKinds.TwoFactorReset,
        to,
        "Your CoreSuite two-factor sign-in was reset",
        """
        A CoreSuite platform administrator reset the two-factor sign-in of your account, and you were signed out on all your devices.

        The next time you sign in with your password, you will be asked to set up two-factor sign-in again with an authenticator app on your phone.

        If you did not ask for this, tell your company's Owner. If you think someone else knows your password, choose a new one with "Forgot your password?" on the sign-in page. This email holds no link and no code.
        """);

    /// <summary>To every member when the deletion is asked for (AC-60.9): the day, how an Owner gets the data, whom to ask. No link.</summary>
    public static AccountEmail CompanyDeletionScheduled(string to, string companyName, string companyId, DateOnly day) => new(
        AccountEmailKinds.CompanyDeletionScheduled,
        to,
        $"{companyName} and its data will be deleted",
        $"""
        {companyName} on CoreSuite is being closed. On {day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)} (New Zealand time) the company and its data will be deleted for good.

        Until then nobody can read or change anything in it. An Owner can still export all data and files: sign in to CoreSuite and open the data export. The company has to keep its records itself.

        If this is wrong, contact the provider of your CoreSuite service before that day and give them this company id: {companyId}
        """);

    public static AccountEmail CompanyDeletionCancelled(string to, string companyName, string companyId) => new(
        AccountEmailKinds.CompanyDeletionCancelled,
        to,
        $"{companyName} will not be deleted",
        $"""
        The deletion of {companyName} on CoreSuite was cancelled. The company is as it was before.

        If you have questions, contact the provider of your CoreSuite service and give them this company id: {companyId}
        """);
}
