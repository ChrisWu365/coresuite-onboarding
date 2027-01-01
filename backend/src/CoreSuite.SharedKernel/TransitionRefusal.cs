using System.Text.RegularExpressions;

namespace CoreSuite.SharedKernel;

/// <summary>The sentence a person reads when a state machine refuses an action: never the name of a trigger or an enum member.</summary>
public static partial class TransitionRefusal
{
    /// <param name="subject">What the status belongs to, for example "candidate".</param>
    /// <param name="status">The status that refused the action.</param>
    public static string Message(string subject, Enum status)
    {
        return $"This is not possible while the status of the {subject} is \"{InWords(status)}\". Reload the page to see what has changed.";
    }

    /// <summary>A status as words for a sentence: <c>ReadyToSend</c> is "ready to send".</summary>
    public static string InWords(Enum status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return WordStart().Replace(status.ToString(), " $0").ToLowerInvariant();
    }

    [GeneratedRegex("(?<!^)[A-Z]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WordStart();
}
