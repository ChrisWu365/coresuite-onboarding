using System.Net;
using System.Text;
using System.Text.Json;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.UnitTests;

/// <summary>Batch sending through the real <c>AddResendEmail</c> wiring with a fake HTTP handler.</summary>
public class ResendEmailBatchTests
{
    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((request, request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class Entries : ILogger<ResendEmailSender>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private static ServiceProvider Build(ResendSettings settings, FakeHandler handler)
    {
        var services = new ServiceCollection();
        services.AddResendEmail(settings).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }

    // The SDK reads each "id" as a Guid, as Resend's real ids are UUIDs.
    private static string Ids(int count) => string.Join(',', Enumerable.Range(0, count).Select(_ => $$"""{"id":"{{Guid.NewGuid()}}"}"""));

    private static ResendSettings Configured => new("re_test_key_123", "hr@example.com");

    private static List<BatchEmail> Emails(int count) =>
        Enumerable.Range(0, count).Select(i => new BatchEmail("Test", $"person{i}@example.com", $"Subject {i}", $"Body {i}")).ToList();

    [Fact]
    [Trait("AC", "AC-07.7")]
    public async Task AC_07_7_One_request_to_the_batch_endpoint_carries_every_email_with_its_own_recipient_and_body()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, $$"""{"data":[{{Ids(3)}}]}""");
        using var provider = Build(Configured, handler);

        var results = await provider.GetRequiredService<IEmailSender>().SendBatchAsync(Emails(3), CancellationToken.None);

        Assert.All(results, result => Assert.True(result.Accepted));
        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.resend.com/emails/batch", request.RequestUri!.ToString());
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        using var json = JsonDocument.Parse(body);
        var items = json.RootElement.EnumerateArray().ToList();
        Assert.Equal(3, items.Count);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("hr@example.com", items[i].GetProperty("from").GetString());
            Assert.Equal([$"person{i}@example.com"], items[i].GetProperty("to").EnumerateArray().Select(e => e.GetString()));
            Assert.Equal($"Subject {i}", items[i].GetProperty("subject").GetString());
            Assert.Equal($"Body {i}", items[i].GetProperty("text").GetString());
        }
    }

    [Fact]
    [Trait("AC", "AC-07.8")]
    public async Task AC_07_8_Permissive_mode_is_requested_and_per_email_errors_are_mapped_by_index()
    {
        // Resend's permissive answer: "data" lists only the accepted emails, "errors" the rejected ones by request index.
        var handler = new FakeHandler(HttpStatusCode.OK, $$"""
            {"data":[{{Ids(2)}}],"errors":[{"index":1,"message":"Invalid `to` field: person1@example.com"},{"index":3,"message":"nope"}]}
            """);
        using var provider = Build(Configured, handler);

        var results = await provider.GetRequiredService<IEmailSender>().SendBatchAsync(Emails(4), CancellationToken.None);

        Assert.Equal([true, false, true, false], results.Select(result => result.Accepted));
        Assert.Equal([null, EmailFailureReason.InvalidRecipient, null, EmailFailureReason.Unknown], results.Select(result => result.Failure));
        var (request, _) = Assert.Single(handler.Calls);
        Assert.Equal("permissive", Assert.Single(request.Headers.GetValues("x-batch-validation")));
    }

    [Fact]
    [Trait("AC", "AC-07.8")]
    public async Task AC_07_8_A_rejection_is_logged_with_the_kind_of_its_own_email_and_a_refused_sender_has_its_reason()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, $$"""
            {"data":[{{Ids(1)}}],"errors":[{"index":1,"message":"Invalid `from` field."},{"index":9,"message":"x"}]}
            """);
        var entries = new Entries();
        var services = new ServiceCollection();
        services.AddResendEmail(Configured).ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton<ILogger<ResendEmailSender>>(entries);
        await using var provider = services.BuildServiceProvider();

        // An index outside the batch is no reason to fail a batch that is already sent.
        var results = await provider.GetRequiredService<IEmailSender>().SendBatchAsync(
            [new BatchEmail("First", "a@example.com", "s", "b"), new BatchEmail("Second", "b@example.com", "s", "b")], CancellationToken.None);

        Assert.Equal([null, EmailFailureReason.SenderNotVerified], results.Select(result => result.Failure));
        Assert.Contains("of kind Second (SenderNotVerified)", entries.Messages[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"statusCode":422,"name":"validation_error","message":"bad"}""")]
    [InlineData(HttpStatusCode.TooManyRequests, """{"statusCode":429,"name":"rate_limit_exceeded","message":"slow"}""")]
    [InlineData(HttpStatusCode.InternalServerError, """{"statusCode":500,"name":"internal_server_error","message":"boom"}""")]
    [InlineData(HttpStatusCode.BadGateway, "not json")]
    [Trait("AC", "AC-07.9")]
    public async Task AC_07_9_A_failed_batch_request_throws(HttpStatusCode status, string body)
    {
        var handler = new FakeHandler(status, body);
        using var provider = Build(Configured, handler);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            provider.GetRequiredService<IEmailSender>().SendBatchAsync(Emails(2), CancellationToken.None));

        Assert.Single(handler.Calls);
    }

    [Fact]
    [Trait("AC", "AC-07.9")]
    public async Task AC_07_9_An_empty_key_throws_not_configured_without_any_HTTP_call()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");
        using var provider = Build(new ResendSettings(string.Empty, string.Empty), handler);

        var exception = await Assert.ThrowsAsync<EmailNotConfiguredException>(() =>
            provider.GetRequiredService<IEmailSender>().SendBatchAsync(Emails(1), CancellationToken.None));

        Assert.Contains("not configured", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(handler.Calls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [Trait("AC", "AC-07.7")]
    public async Task AC_07_7_An_empty_batch_or_one_over_100_is_refused_without_any_HTTP_call(int count)
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");
        using var provider = Build(Configured, handler);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.GetRequiredService<IEmailSender>().SendBatchAsync(Emails(count), CancellationToken.None));

        Assert.Empty(handler.Calls);
    }

    [Fact]
    [Trait("AC", "AC-07.7")]
    public async Task AC_07_7_A_batch_of_exactly_100_is_sent_in_one_request()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, $$"""{"data":[{{Ids(100)}}]}""");
        using var provider = Build(Configured, handler);

        var results = await provider.GetRequiredService<IEmailSender>().SendBatchAsync(Emails(100), CancellationToken.None);

        Assert.Equal(100, results.Count);
        Assert.Single(handler.Calls);
    }
}
