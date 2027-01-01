using System.Net;
using System.Text;
using System.Text.Json;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

public class ResendEmailSenderTests
{
    private const string Key = "re_test_key_123";

    /// <summary>Answers every request with a canned response (or delay) and records what was sent.</summary>
    private sealed class FakeHandler(HttpStatusCode status = HttpStatusCode.OK, string body = "{\"id\":\"3f2c8d3e-6c1f-4c2b-9a41-0d3b6a3f3f11\"}", bool hang = false) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((request, request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
            if (hang)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static ServiceProvider Build(ResendSettings settings, FakeHandler handler, TimeSpan? timeout = null)
    {
        var services = new ServiceCollection();
        var builder = services.AddResendEmail(settings).ConfigurePrimaryHttpMessageHandler(() => handler);
        if (timeout is not null)
        {
            builder.ConfigureHttpClient(client => client.Timeout = timeout.Value);
        }

        return services.BuildServiceProvider();
    }

    private static IConfiguration Configuration(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(pair => pair.Key, pair => pair.Value)).Build();

    private static ResendSettings Configured => new(Key, "hr@example.com");

    [Fact]
    [Trait("AC", "AC-07.1")]
    public async Task AC_07_1_Sends_a_plain_text_email_to_the_Resend_API()
    {
        var handler = new FakeHandler();
        using var provider = Build(Configured, handler);

        await provider.GetRequiredService<IEmailSender>().SendAsync("Test", "jo@example.com", "Hello", "Plain body", CancellationToken.None);

        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.resend.com/emails", request.RequestUri!.ToString());
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal(Key, request.Headers.Authorization.Parameter);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("hr@example.com", root.GetProperty("from").GetString());
        Assert.Equal(["jo@example.com"], root.GetProperty("to").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("Hello", root.GetProperty("subject").GetString());
        Assert.Equal("Plain body", root.GetProperty("text").GetString());
        Assert.False(root.TryGetProperty("html", out var html) && html.ValueKind == JsonValueKind.String);
        Assert.False(root.TryGetProperty("attachments", out var attachments) && attachments.ValueKind == JsonValueKind.Array && attachments.GetArrayLength() > 0);
    }

    [Fact]
    [Trait("AC", "AC-07.1")]
    public async Task AC_07_1_Sends_the_attachment_with_file_name_bytes_and_content_type()
    {
        var handler = new FakeHandler();
        using var provider = Build(Configured, handler);
        byte[] pdf = [1, 2, 3, 250];

        await provider.GetRequiredService<IEmailSender>().SendAsync(
            "Test", "jo@example.com", "Contract", "See attached", CancellationToken.None, [new EmailAttachment("contract.pdf", pdf)]);

        using var json = JsonDocument.Parse(Assert.Single(handler.Calls).Body);
        var attachment = Assert.Single(json.RootElement.GetProperty("attachments").EnumerateArray());
        Assert.Equal("contract.pdf", attachment.GetProperty("filename").GetString());
        Assert.Equal(pdf, Convert.FromBase64String(attachment.GetProperty("content").GetString()!));
        Assert.Equal("application/pdf", attachment.GetProperty("content_type").GetString());
    }

    [Fact]
    [Trait("AC", "AC-07.2")]
    public async Task AC_07_2_An_empty_key_throws_not_configured_without_any_HTTP_call()
    {
        var handler = new FakeHandler();
        using var provider = Build(new ResendSettings(string.Empty, string.Empty), handler);

        var exception = await Assert.ThrowsAsync<EmailNotConfiguredException>(() =>
            provider.GetRequiredService<IEmailSender>().SendAsync("Test", "jo@example.com", "s", "b", CancellationToken.None));

        Assert.Contains("not configured", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(handler.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-address")]
    [InlineData("HR <hr@example.com>")]
    [Trait("AC", "AC-07.3")]
    public void AC_07_3_A_key_without_a_valid_From_stops_startup_naming_the_setting(string from)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddResendEmail(new ResendSettings(Key, from)));

        Assert.Contains("Resend:From", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-07.3")]
    public void AC_07_3_No_key_needs_no_From_and_a_valid_pair_is_accepted()
    {
        new ServiceCollection().AddResendEmail(new ResendSettings(string.Empty, string.Empty));
        new ServiceCollection().AddResendEmail(new ResendSettings(Key, "hr@example.com"));
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, "{\"statusCode\":422,\"name\":\"validation_error\",\"message\":\"domain not verified\"}")]
    [InlineData(HttpStatusCode.Unauthorized, "{\"statusCode\":401,\"name\":\"restricted_api_key\",\"message\":\"nope\"}")]
    [InlineData(HttpStatusCode.TooManyRequests, "{\"statusCode\":429,\"name\":\"rate_limit_exceeded\",\"message\":\"slow down\"}")]
    [InlineData(HttpStatusCode.InternalServerError, "{\"statusCode\":500,\"name\":\"internal_server_error\",\"message\":\"boom\"}")]
    [InlineData(HttpStatusCode.BadGateway, "not json")]
    [Trait("AC", "AC-07.4")]
    public async Task AC_07_4_Any_non_success_answer_throws(HttpStatusCode status, string body)
    {
        var handler = new FakeHandler(status, body);
        using var provider = Build(Configured, handler);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            provider.GetRequiredService<IEmailSender>().SendAsync("Test", "jo@example.com", "s", "b", CancellationToken.None));

        Assert.Single(handler.Calls);
    }

    [Fact]
    [Trait("AC", "AC-07.4")]
    public async Task AC_07_4_No_answer_within_the_timeout_throws()
    {
        var handler = new FakeHandler(hang: true);
        using var provider = Build(Configured, handler, TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<Exception>(() =>
            provider.GetRequiredService<IEmailSender>().SendAsync("Test", "jo@example.com", "s", "b", CancellationToken.None));
    }

    [Fact]
    [Trait("AC", "AC-07.4")]
    public async Task AC_07_4_The_real_ten_second_timeout_is_the_one_on_the_client_the_SDK_uses()
    {
        // Behavioural proof: the handler records the token it is given; HttpClient cancels it when its Timeout elapses,
        // so a token that is cancellable and not yet cancelled shows the SDK's client applies a timeout to its requests.
        var handler = new TokenSpyHandler();
        var services = new ServiceCollection();
        var builder = services.AddResendEmail(Configured).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IEmailSender>().SendAsync("Test", "jo@example.com", "s", "b", CancellationToken.None);

        Assert.True(handler.Token.CanBeCanceled);
        // Coupling: the SDK registers its typed client (AddHttpClient<IResend, ResendClient>) under the service type name; the factory client carries the 10 s timeout.
        Assert.Equal(nameof(Resend.IResend), builder.Name);
        Assert.Equal(TimeSpan.FromSeconds(10), provider.GetRequiredService<IHttpClientFactory>().CreateClient(builder.Name).Timeout);
    }

    private sealed class TokenSpyHandler : HttpMessageHandler
    {
        public CancellationToken Token { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"3f2c8d3e-6c1f-4c2b-9a41-0d3b6a3f3f11\"}", Encoding.UTF8, "application/json"),
            });
        }
    }

    [Fact]
    [Trait("AC", "AC-07.6")]
    public async Task AC_07_6_The_email_port_is_Resend_and_no_SMTP_library_is_referenced()
    {
        var handler = new FakeHandler();
        using var provider = Build(Configured, handler);

        // Slice 18: the port is the counting decorator (AC-18.2) around the one real sender; a send through it reaches Resend's HTTP API.
        var port = provider.GetRequiredService<IEmailSender>();
        Assert.IsType<MeteredEmailSender>(port);
        await port.SendAsync("Test", "jo@example.com", "Hello", "Plain body", CancellationToken.None);
        Assert.Equal("https://api.resend.com/emails", Assert.Single(handler.Calls).Request.RequestUri!.ToString());
        var referenced = typeof(IEmailSender).Assembly.GetReferencedAssemblies().Select(a => a.Name);
        Assert.DoesNotContain(referenced, name => name is not null && (name.StartsWith("MailKit", StringComparison.Ordinal) || name.StartsWith("MimeKit", StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("AC", "AC-07.5")]
    public void AC_07_5_Settings_are_read_trimmed_and_ToString_never_prints_the_key()
    {
        var settings = ResendSettings.FromConfiguration(Configuration(("Resend:ApiKey", $"  {Key} "), ("Resend:From", " hr@example.com ")));

        Assert.Equal(new ResendSettings(Key, "hr@example.com"), settings);
        Assert.DoesNotContain(Key, settings.ToString(), StringComparison.Ordinal);
        Assert.Contains("hr@example.com", settings.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-07.5")]
    public void AC_07_5_Missing_settings_default_to_empty()
    {
        Assert.Equal(new ResendSettings(string.Empty, string.Empty), ResendSettings.FromConfiguration(Configuration()));
    }
}
