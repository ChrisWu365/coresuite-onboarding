using System.Net;
using System.Text;
using System.Text.Json;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

/// <summary>The company's name as the sender's display name and its reply-to address, through the real Resend wiring (slice 42, AC-34.19, AC-34.20).</summary>
public class ResendEmailIdentityTests
{
    private sealed class FakeHandler(string body) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static ServiceProvider Build(FakeHandler handler)
    {
        var services = new ServiceCollection();
        services.AddResendEmail(new ResendSettings("re_test_key_123", "hr@example.com")).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }

    private static FakeHandler Single() => new($$"""{"id":"{{Guid.NewGuid()}}"}""");

    private static JsonElement Sent(FakeHandler handler) => JsonDocument.Parse(Assert.Single(handler.Bodies)).RootElement;

    [Fact]
    [Trait("AC", "AC-34.19")]
    [Trait("AC", "AC-34.20")]
    public async Task A_company_email_has_the_company_name_as_display_name_next_to_the_platforms_address_and_the_reply_to()
    {
        var handler = Single();
        using var provider = Build(handler);

        await provider.GetRequiredService<IEmailSender>().SendAsync(
            "Test", "jo@example.com", "s", "b", CancellationToken.None, identity: new EmailSenderIdentity("Acme Ltd", "people@acme.example"));

        var root = Sent(handler);
        Assert.Equal("\"Acme Ltd\" <hr@example.com>", root.GetProperty("from").GetString());
        Assert.Equal("people@acme.example", root.GetProperty("reply_to").ToString().Trim('[', ']', '"', ' ', '\r', '\n'));
    }

    [Fact]
    [Trait("AC", "AC-34.20")]
    public async Task Without_a_reply_to_the_email_has_none_and_without_an_identity_the_sender_is_the_platforms_own()
    {
        var withName = Single();
        using (var provider = Build(withName))
        {
            await provider.GetRequiredService<IEmailSender>().SendAsync(
                "Test", "jo@example.com", "s", "b", CancellationToken.None, identity: new EmailSenderIdentity("Acme Ltd", null));
        }

        var plain = Single();
        using (var provider = Build(plain))
        {
            await provider.GetRequiredService<IEmailSender>().SendAsync("Test", "jo@example.com", "s", "b", CancellationToken.None);
        }

        Assert.False(Sent(withName).TryGetProperty("reply_to", out var first) && first.ValueKind is not JsonValueKind.Null);
        Assert.Equal("\"Acme Ltd\" <hr@example.com>", Sent(withName).GetProperty("from").GetString());
        Assert.Equal("hr@example.com", Sent(plain).GetProperty("from").GetString());
        Assert.False(Sent(plain).TryGetProperty("reply_to", out var second) && second.ValueKind is not JsonValueKind.Null);
    }

    [Fact]
    [Trait("AC", "AC-34.19")]
    public async Task A_name_with_line_breaks_or_a_comma_cannot_add_a_header_or_a_second_sender()
    {
        var handler = Single();
        using var provider = Build(handler);

        await provider.GetRequiredService<IEmailSender>().SendAsync(
            "Test", "jo@example.com", "s", "b", CancellationToken.None, identity: new EmailSenderIdentity("Acme\r\nBcc: x@evil.example, Ltd", null));

        var from = Sent(handler).GetProperty("from").GetString()!;
        Assert.DoesNotContain('\r', from);
        Assert.DoesNotContain('\n', from);
        // One mailbox only: the comma stays inside a quoted display name (MailAddress always quotes the name, which is the same mailbox as the plain form).
        Assert.Equal("hr@example.com", System.Net.Mail.MailAddress.TryCreate(from, out var parsed) ? parsed.Address : null);
        Assert.EndsWith("<hr@example.com>", from, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-34.19")]
    [Trait("AC", "AC-34.20")]
    public async Task Each_email_of_a_batch_keeps_its_own_identity()
    {
        var ids = string.Join(',', Enumerable.Range(0, 2).Select(_ => $$"""{"id":"{{Guid.NewGuid()}}"}"""));
        var handler = new FakeHandler($$"""{"data":[{{ids}}]}""");
        using var provider = Build(handler);

        await provider.GetRequiredService<IEmailSender>().SendBatchAsync(
            [
                new BatchEmail("Test", "a@example.com", "s", "b", new EmailSenderIdentity("Acme Ltd", "people@acme.example")),
                new BatchEmail("Test", "b@example.com", "s", "b"),
            ],
            CancellationToken.None);

        var items = JsonDocument.Parse(Assert.Single(handler.Bodies)).RootElement.EnumerateArray().ToList();
        Assert.Equal("\"Acme Ltd\" <hr@example.com>", items[0].GetProperty("from").GetString());
        Assert.Contains("people@acme.example", items[0].GetProperty("reply_to").ToString(), StringComparison.Ordinal);
        Assert.Equal("hr@example.com", items[1].GetProperty("from").GetString());
    }
}
