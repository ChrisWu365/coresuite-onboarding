using System.Net;
using System.Net.Sockets;
using System.Text;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

/// <summary>What the answers of Resend (https://resend.com/docs/api-reference/errors) mean for the person who waits for the email.</summary>
[Trait("AC", "AC-07.4")]
public class EmailFailureTests
{
    private const string Recipient = "jo.smith@example.com";

    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    private static async Task<Exception> SendAsync(HttpStatusCode status, string name, string message, string key = "re_test")
    {
        var services = new ServiceCollection();
        services.AddResendEmail(new ResendSettings(key, "hr@example.com"))
            .ConfigurePrimaryHttpMessageHandler(() => new Answer(status, $$"""{"statusCode":{{(int)status}},"name":"{{name}}","message":"{{message}}"}"""));
        await using var provider = services.BuildServiceProvider();
        return (await Record.ExceptionAsync(() =>
            provider.GetRequiredService<IEmailSender>().SendAsync("Test", Recipient, "s", "b", CancellationToken.None)))!;
    }

    [Theory]
    [InlineData(422, "validation_error", "Invalid `to` field. The email address needs to follow the `email@example.com` format.", EmailFailureReason.InvalidRecipient)]
    [InlineData(403, "validation_error", "The `example.com` domain is not verified. Please, add and verify your domain.", EmailFailureReason.SenderNotVerified)]
    [InlineData(403, "validation_error", "You can only send testing emails to your own email address (`me@example.com`).", EmailFailureReason.SenderNotVerified)]
    [InlineData(401, "validation_error", "API key is invalid", EmailFailureReason.KeyRefused)]
    [InlineData(400, "validation_error", "API key is invalid", EmailFailureReason.KeyRefused)]
    [InlineData(403, "restricted_api_key", "API key is not active", EmailFailureReason.KeyRefused)]
    [InlineData(401, "missing_api_key", "Missing API Key", EmailFailureReason.KeyRefused)]
    [InlineData(429, "daily_quota_exceeded", "You have exceeded your daily email sending quota.", EmailFailureReason.DailyLimitReached)]
    [InlineData(429, "monthly_quota_exceeded", "You have exceeded your monthly email sending quota.", EmailFailureReason.MonthlyLimitReached)]
    [InlineData(429, "rate_limit_exceeded", "Too many requests.", EmailFailureReason.Unavailable)]
    [InlineData(429, "something_new", "Slow down.", EmailFailureReason.Unavailable)]
    [InlineData(500, "application_error", "An unexpected error occurred.", EmailFailureReason.Unavailable)]
    [InlineData(503, "service_unavailable", "API is temporarily unavailable", EmailFailureReason.Unavailable)]
    [InlineData(422, "validation_error", "An error was found with one or more fields in the request.", EmailFailureReason.Unknown)]
    public async Task Each_answer_of_the_service_has_its_reason(int status, string name, string message, EmailFailureReason expected) =>
        Assert.Equal(expected, EmailFailures.ReasonOf(await SendAsync((HttpStatusCode)status, name, message)));

    [Fact]
    public async Task Without_a_key_the_reason_is_that_email_is_not_set_up() =>
        Assert.Equal(EmailFailureReason.NotConfigured, EmailFailures.ReasonOf(await SendAsync(HttpStatusCode.OK, "x", "x", key: string.Empty)));

    [Fact]
    public void A_timeout_and_a_network_failure_are_worth_trying_again_and_an_unexpected_exception_is_not()
    {
        Assert.Equal(EmailFailureReason.Unavailable, EmailFailures.ReasonOf(new TaskCanceledException()));
        Assert.Equal(EmailFailureReason.Unavailable, EmailFailures.ReasonOf(new HttpRequestException()));
        Assert.Equal(EmailFailureReason.Unavailable, EmailFailures.ReasonOf(new SocketException()));
        Assert.Equal(EmailFailureReason.Unknown, EmailFailures.ReasonOf(new InvalidOperationException()));
    }

    [Fact]
    public void Only_reasons_that_go_away_by_themselves_say_try_again()
    {
        var retry = Enum.GetValues<EmailFailureReason>()
            .Where(reason => $"{EmailFailures.Describe(reason)}{EmailFailures.DescribeForOperator(reason)}".Contains("Try again", StringComparison.Ordinal));

        Assert.Equal([EmailFailureReason.DailyLimitReached, EmailFailureReason.Unavailable], retry);
    }

    [Fact]
    public void Every_reason_has_its_own_code_and_sentence()
    {
        var reasons = Enum.GetValues<EmailFailureReason>();

        Assert.Equal(reasons.Length, reasons.Select(EmailFailures.CodeOf).Distinct().Count());
        Assert.Equal(reasons.Length, reasons.Select(EmailFailures.Describe).Distinct().Count());
        Assert.Equal(reasons.Length, reasons.Select(EmailFailures.DescribeForOperator).Distinct().Count());
    }

    [Fact]
    public async Task The_log_holds_the_answer_and_the_stack_but_never_an_address()
    {
        var exception = await SendAsync(HttpStatusCode.UnprocessableEntity, "validation_error", $"Invalid `to` field: <{Recipient}>, {Recipient.ToUpperInvariant()}");

        var details = EmailFailures.LogDetails(new HttpRequestException("outer", exception));

        Assert.Contains("HttpRequestException: outer", details, StringComparison.Ordinal);
        Assert.Contains("caused by ResendException [ValidationError, HTTP 422]: Invalid `to` field: <[address]>, [address]", details, StringComparison.Ordinal);
        Assert.DoesNotContain("smith", details, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(nameof(ResendEmailSender), details, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"o' connor\"@example.com is not valid")]
    [InlineData("o'connor@example.com is not valid")]
    [InlineData("'o'connor@example.com' is not valid")]
    [InlineData("`o'connor@example.com` is not valid")]
    public void The_log_holds_no_part_of_an_address_with_an_apostrophe_or_a_quoted_space(string message)
    {
        var details = EmailFailures.LogDetails(new HttpRequestException(message));

        Assert.Contains("[address]", details, StringComparison.Ordinal);
        Assert.DoesNotContain("o'", details, StringComparison.Ordinal);
        Assert.DoesNotContain("connor", details, StringComparison.Ordinal);
    }

    [Fact]
    public void The_log_never_quotes_an_error_from_outside_the_mail_path()
    {
        var details = EmailFailures.LogDetails(new InvalidOperationException("IRD 49-091-850", new FormatException("'49-091-850' is not valid")));

        Assert.Contains(nameof(InvalidOperationException), details, StringComparison.Ordinal);
        Assert.Contains(nameof(FormatException), details, StringComparison.Ordinal);
        Assert.DoesNotContain("49-091-850", details, StringComparison.Ordinal);
    }

    private enum Sample
    {
        ReadyToSend,
    }

    [Fact]
    public void A_refused_transition_names_the_status_in_words() => Assert.Equal(
        "This is not possible while the status of the contract is \"ready to send\". Reload the page to see what has changed.",
        TransitionRefusal.Message("contract", Sample.ReadyToSend));
}
