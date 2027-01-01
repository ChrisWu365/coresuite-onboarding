using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.RegularExpressions;
using Resend;

namespace CoreSuite.SharedKernel;

/// <summary>Reads the failures of Resend: for people (<see cref="ReasonOf(Exception)"/>) and for the log (<see cref="Details"/>).</summary>
internal static partial class ResendFailures
{
    public static EmailFailureReason ReasonOf(Exception exception) => exception is ResendException failure
        ? ReasonOf(failure)
        : EmailFailureReason.Unknown;

    // Resend answers a wrong key, an unverified domain and a bad address with the same name, validation_error
    // (https://resend.com/docs/api-reference/errors), so the status and the named field decide. Anything else stays Unknown.
    private static EmailFailureReason ReasonOf(ResendException failure) => failure.ErrorType switch
    {
        ErrorType.MissingApiKey or ErrorType.InvalidApiKey or ErrorType.RestrictedApiKey or ErrorType.InvalidAccess => EmailFailureReason.KeyRefused,
        ErrorType.InvalidFromAddress => EmailFailureReason.SenderNotVerified,
        ErrorType.RateLimitExceeded or ErrorType.HttpSendFailed or ErrorType.ServiceUnavailable or ErrorType.ApplicationError
            or ErrorType.InternalServerError or ErrorType.DnsLookupFailed => EmailFailureReason.Unavailable,
        // Also a 429 without Resend's own text, for example from a proxy; the quotas are their own exception.
        _ when failure.StatusCode is HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError => EmailFailureReason.Unavailable,
        _ when failure.StatusCode == HttpStatusCode.Unauthorized || Mentions(failure.Message, "API key") => EmailFailureReason.KeyRefused,
        ErrorType.ValidationError when failure.StatusCode == HttpStatusCode.Forbidden => EmailFailureReason.SenderNotVerified,
        ErrorType.ValidationError => ReasonOfRejection(failure.Message),
        _ => EmailFailureReason.Unknown,
    };

    /// <summary>The reason of one rejected email; the message names the field that is wrong.</summary>
    public static EmailFailureReason ReasonOfRejection(string? message) => message switch
    {
        _ when Mentions(message, "`to`") => EmailFailureReason.InvalidRecipient,
        _ when Mentions(message, "`from`") => EmailFailureReason.SenderNotVerified,
        _ => EmailFailureReason.Unknown,
    };

    /// <summary>
    /// Everything about a failure that may be in the log: each exception of the chain with its stack. The message is kept only for the
    /// exceptions of the mail path, without addresses. Composing an email also reads the database, files and encrypted fields, and
    /// the text of such an error can quote a personal value.
    /// </summary>
    public static string Details(Exception exception)
    {
        var chain = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var answer = current is ResendException failure ? $" [{failure.ErrorType}, HTTP {(int?)failure.StatusCode}]" : string.Empty;
            var message = IsOfTheMailPath(current) ? $": {WithoutAddresses(current.Message)}" : string.Empty;
            chain.Add($"{current.GetType().Name}{answer}{message}{Environment.NewLine}{current.StackTrace}");
        }

        return string.Join($"{Environment.NewLine}caused by ", chain);
    }

    private static bool IsOfTheMailPath(Exception exception) => exception is ResendException or HttpRequestException or SocketException
        or AuthenticationException or TimeoutException or OperationCanceledException or EmailNotConfiguredException or EmailQuotaExceededException;

    public static string WithoutAddresses(string text) => Address().Replace(text, "[address]");

    private static bool Mentions(string? message, string part) => message?.Contains(part, StringComparison.OrdinalIgnoreCase) == true;

    // Everything around an @ up to a space, a bracket or a quote: too much is better than half an address. An apostrophe is no
    // end, because an address can hold one (o'connor@example.com), and a quoted first part can hold spaces.
    [GeneratedRegex("""(?:"[^"]{0,64}"|[^\s<>()\[\]"`,;])*@[^\s<>()\[\]"`,;]*""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Address();
}
