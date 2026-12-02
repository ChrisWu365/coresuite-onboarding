using System.Net;
using System.Net.Sockets;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace CoreSuite.UnitTests;

public class SmtpEmailSenderTests
{
    private static IConfiguration Configuration(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(pair => pair.Key, pair => pair.Value)).Build();

    [Fact]
    public void Settings_default_to_no_host_and_port_587()
    {
        var settings = SmtpSettings.FromConfiguration(Configuration());

        Assert.Equal(new SmtpSettings(string.Empty, 587, string.Empty, string.Empty, string.Empty), settings);
    }

    [Fact]
    public void Settings_are_read_from_the_smtp_section()
    {
        var settings = SmtpSettings.FromConfiguration(Configuration(
            ("Smtp:Host", " smtp.example.com "),
            ("Smtp:Port", "2525"),
            ("Smtp:User", "mailer"),
            ("Smtp:Password", " secret "),
            ("Smtp:From", "hr@example.com")));

        // The password is taken as is; a space can be part of it.
        Assert.Equal(new SmtpSettings("smtp.example.com", 2525, "mailer", " secret ", "hr@example.com"), settings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    public void An_empty_or_invalid_port_falls_back_to_587(string port)
    {
        // Compose passes unset optional variables as empty strings.
        var settings = SmtpSettings.FromConfiguration(Configuration(("Smtp:Host", ""), ("Smtp:Port", port)));

        Assert.Equal(587, settings.Port);
        Assert.Equal(string.Empty, settings.Host);
    }

    [Fact]
    public void The_text_form_of_the_settings_never_contains_the_password()
    {
        var text = new SmtpSettings("smtp.example.com", 587, "mailer", "s3cret-value", "hr@example.com").ToString();

        Assert.DoesNotContain("s3cret-value", text, StringComparison.Ordinal);
        Assert.Contains("smtp.example.com", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sending_without_a_configured_host_fails_before_any_connection()
    {
        var sender = new SmtpEmailSender(new SmtpSettings(string.Empty, 587, string.Empty, string.Empty, string.Empty));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendAsync("jane@example.com", "Subject", "Body", CancellationToken.None));

        Assert.Contains("not configured", exception.Message);
    }

    [Fact]
    public async Task An_unreachable_server_makes_the_send_throw()
    {
        // A port that was just released: nothing listens on it, so the connection is refused.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var sender = new SmtpEmailSender(new SmtpSettings("127.0.0.1", port, "mailer", "secret", "hr@example.com"));

        await Assert.ThrowsAnyAsync<Exception>(() => sender.SendAsync("jane@example.com", "Subject", "Body", CancellationToken.None));
    }

    [Fact]
    public async Task An_invalid_recipient_is_rejected()
    {
        var sender = new SmtpEmailSender(new SmtpSettings("127.0.0.1", 587, string.Empty, string.Empty, "hr@example.com"));

        await Assert.ThrowsAnyAsync<FormatException>(() => sender.SendAsync("not an address <", "Subject", "Body", CancellationToken.None));
    }
}
