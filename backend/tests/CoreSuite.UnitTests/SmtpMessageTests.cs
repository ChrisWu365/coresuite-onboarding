using CoreSuite.SharedKernel;
using MimeKit;

namespace CoreSuite.UnitTests;

/// <summary>The message the SMTP sender hands to the mail server, built without a server.</summary>
public class SmtpMessageTests
{
    private static readonly SmtpSettings Settings = new("smtp.example.com", 587, "mailer@example.com", "x", "hr@example.com");

    [Fact]
    public void Without_an_attachment_the_message_is_plain_text()
    {
        using var message = SmtpEmailSender.BuildMessage(Settings, "jane@example.com", "Hello", "Body text", null);

        var text = Assert.IsType<TextPart>(message.Body);
        Assert.Equal("Body text", text.Text);
        Assert.Equal("hr@example.com", Assert.Single(message.From.Mailboxes).Address);
        Assert.Equal("jane@example.com", Assert.Single(message.To.Mailboxes).Address);
    }

    [Fact]
    public void With_a_pdf_attachment_the_message_is_multipart_with_the_text_and_the_file()
    {
        var pdf = new byte[] { 0x25, 0x50, 0x44, 0x46, 1, 2, 3 };

        using var message = SmtpEmailSender.BuildMessage(
            Settings, "jane@example.com", "Contract", "See attached", new EmailAttachment("agreement.pdf", pdf));

        var multipart = Assert.IsType<Multipart>(message.Body);
        Assert.Equal("See attached", message.TextBody);
        var attachment = Assert.IsType<MimePart>(Assert.Single(message.Attachments));
        Assert.Equal("application/pdf", attachment.ContentType.MimeType);
        Assert.Equal("agreement.pdf", attachment.FileName);
        using var content = new MemoryStream();
        attachment.Content!.DecodeTo(content);
        Assert.Equal(pdf, content.ToArray());
        Assert.Equal(2, multipart.Count);
    }

    [Fact]
    public void The_sender_falls_back_to_the_login_when_no_from_address_is_set()
    {
        using var message = SmtpEmailSender.BuildMessage(Settings with { From = string.Empty }, "jane@example.com", "S", "B", null);

        Assert.Equal("mailer@example.com", Assert.Single(message.From.Mailboxes).Address);
    }
}
