using Microsoft.AspNetCore.Identity;
using CoreSuite.Modules.Identity.Security;

namespace CoreSuite.Api.Auth;

public enum PasswordOutcome
{
    Done,
    InvalidLink,
    WrongCurrent,
    Refused,
}

/// <summary>What a password page shows: the outcome and, when the new password was refused, why (texts for the person).</summary>
public sealed record PasswordResult(PasswordOutcome Outcome, IReadOnlyList<string> Reasons)
{
    public static readonly PasswordResult Done = new(PasswordOutcome.Done, []);

    public static readonly PasswordResult InvalidLink = new(PasswordOutcome.InvalidLink, []);

    public static readonly PasswordResult WrongCurrent = new(PasswordOutcome.WrongCurrent, []);

    public static PasswordResult Refused(IEnumerable<IdentityError> errors) =>
        new(PasswordOutcome.Refused, [.. errors.Select(error => Describe(error.Code)).Distinct()]);

    // Our own words for the rule, as the prototype has them; anything else Identity may say is not shown as it is.
    private static string Describe(string code) => code switch
    {
        nameof(IdentityErrorDescriber.PasswordTooShort) => "Use at least 8 characters.",
        AccountPasswordValidator.TooCommonCode => AccountPasswordValidator.TooCommonMessage,
        AccountPasswordValidator.IsEmailCode => AccountPasswordValidator.IsEmailMessage,
        _ => "This password is not accepted. Choose another.",
    };
}
