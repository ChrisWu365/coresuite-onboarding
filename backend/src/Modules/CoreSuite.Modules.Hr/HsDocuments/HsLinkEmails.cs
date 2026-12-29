namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>The rules of link emails sent to many people.</summary>
public static class HsLinkEmails
{
    /// <summary>
    /// A person who got a link in this time, by email or copied, is left out: a repeated request emails nobody twice, and a link just
    /// copied keeps working. After it, a repeat is a wanted reminder.
    /// </summary>
    public static readonly TimeSpan QuietPeriod = TimeSpan.FromHours(24);
}
