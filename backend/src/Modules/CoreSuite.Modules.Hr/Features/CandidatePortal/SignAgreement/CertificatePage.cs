using CoreSuite.Modules.Hr.Contracts;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>The appended Certificate of Completion page (AC-14.3).</summary>
internal static class CertificatePage
{
    public const string Heading = "Certificate of Completion";
    public const string ConsentStatement =
        "I consent to receiving and signing this Individual Employment Agreement electronically under the Contract and Commercial Law Act 2017.";

    private const double Margin = 48;
    private const double LabelWidth = 130;

    public static void Draw(PdfPage page, SealDetails details)
    {
        using var graphics = XGraphics.FromPdfPage(page);
        var title = new XFont(LiberationFontResolver.FamilyName, 20, XFontStyleEx.Bold);
        var label = new XFont(LiberationFontResolver.FamilyName, 9, XFontStyleEx.Bold);
        var value = new XFont(LiberationFontResolver.FamilyName, 9, XFontStyleEx.Regular);
        var valueWidth = page.Width.Point - (2 * Margin) - LabelWidth;

        var y = Margin + 16;
        graphics.DrawString(Heading, title, XBrushes.Black, new XPoint(Margin, y), TextLayout.Baseline);
        y += 28;

        var rows = new (string Label, string Value)[]
        {
            ("Agreement", details.AgreementTitle),
            ("Signer (legal full name)", details.LegalFullName),
            ("Email", details.Email),
            ("Signed at (UTC)", details.SignedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", System.Globalization.CultureInfo.InvariantCulture)),
            ("Signed at (New Zealand)", WorkCalendar.FormatNz(details.SignedAt)),
            ("IP address", details.IpAddress),
            ("User agent", Truncate(details.UserAgent, ContractSignature.UserAgentMaxLength)),
            ("Consent", $"{ConsentStatement} Consent given."),
            ("Signature method", details.Method.ToString()),
            ("Unsigned agreement SHA-256", details.UnsignedSha256),
            ("Contract id", details.ContractId.ToString()),
        };
        foreach (var (rowLabel, rowValue) in rows)
        {
            var lines = TextLayout.Wrap(graphics, value, rowValue, valueWidth);
            graphics.DrawString(rowLabel, label, XBrushes.Black, new XPoint(Margin, y), TextLayout.Baseline);
            foreach (var line in lines)
            {
                graphics.DrawString(line, value, XBrushes.Black, new XPoint(Margin + LabelWidth, y), TextLayout.Baseline);
                y += value.Height;
            }

            y += 6;
        }

        DrawSignature(graphics, label, details.Method, details.DrawnPng, details.TypedName ?? details.LegalFullName, new XPoint(Margin, y + 8));
    }

    // The record keeps at most this much; a longer value would also push the signature box off the page.
    private static string Truncate(string value, int max) => value.Length > max ? value[..max] : value;

    /// <summary>The labelled signature box; the H&amp;S acknowledgement draws its signature the same way.</summary>
    internal static void DrawSignature(
        XGraphics graphics, XFont label, SignatureMethod method, byte[]? drawnPng, string typedName, XPoint origin)
    {
        graphics.DrawString("Signature", label, XBrushes.Black, new XPoint(origin.X, origin.Y), TextLayout.Baseline);
        var box = new XRect(origin.X + LabelWidth, origin.Y - 10, 260, 90);
        graphics.DrawRectangle(new XPen(XColors.LightGray, 0.75), box);
        if (method == SignatureMethod.Drawn && drawnPng is { } png)
        {
            using var stream = new MemoryStream(png);
            using var image = XImage.FromStream(stream);
            var scale = Math.Min((box.Width - 10) / image.PointWidth, (box.Height - 10) / image.PointHeight);
            var width = image.PointWidth * scale;
            var height = image.PointHeight * scale;
            graphics.DrawImage(image, box.X + ((box.Width - width) / 2), box.Y + ((box.Height - height) / 2), width, height);
            return;
        }

        // A typed signature is the name in an italic face, the usual way to show one.
        var italic = new XFont(LiberationFontResolver.FamilyName, 26, XFontStyleEx.Italic);
        graphics.DrawString(typedName, italic, XBrushes.Black, new XPoint(box.X + 8, box.Y + 55), TextLayout.Baseline);
    }
}
