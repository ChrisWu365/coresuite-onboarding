using System.Globalization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignInduction;

/// <summary>One locked H&amp;S version as the acknowledgement records it (AC-16.7).</summary>
internal sealed record AcknowledgedVersion(
    string Title, int Version, string PdfSha256, HsCompletion Completion, DateTimeOffset CompletedAt, int Attempts);

/// <summary>What the acknowledgement PDF states about one signing.</summary>
internal sealed record AcknowledgementDetails(
    string LegalFullName,
    string Email,
    IReadOnlyList<AcknowledgedVersion> Versions,
    DateTimeOffset SignedAt,
    string IpAddress,
    string UserAgent,
    SignatureMethod Method,
    string? TypedName,
    byte[]? DrawnPng);

/// <summary>
/// The signed H&amp;S acknowledgement (AC-16.7, AC-16.9): bytes out, no I/O, any failure throws before the caller has
/// written anything. The hash per version ties the declaration to the exact files the candidate read.
/// </summary>
internal static class HsAcknowledgementPdf
{
    public const string Heading = "Health and Safety Acknowledgement";
    public const string Declaration =
        "I have read and understood the Health and Safety documents above. I will follow them and the site's food safety and hygiene rules.";
    /// <summary>With nothing assigned the signer cannot have read anything, and a signed statement has to be true (AC-48.23).</summary>
    public const string DeclarationWithoutDocuments =
        "No Health and Safety documents were assigned to me. I will follow the site's food safety and hygiene rules.";
    public const string NoDocuments = "No Health and Safety documents were assigned.";

    private const double Margin = 48;
    private const double LabelWidth = 130;

    public static byte[] Build(AcknowledgementDetails details)
    {
        LiberationFontResolver.EnsureRegistered();
        using var document = new PdfDocument();
        document.Info.Title = Heading;
        var page = new Pager(document);
        var label = new XFont(LiberationFontResolver.FamilyName, 9, XFontStyleEx.Bold);
        var value = new XFont(LiberationFontResolver.FamilyName, 9, XFontStyleEx.Regular);

        page.Write(Heading, new XFont(LiberationFontResolver.FamilyName, 20, XFontStyleEx.Bold), Margin);
        page.Gap(10);
        page.Row("Name (legal full name)", details.LegalFullName, label, value);
        page.Row("Email", details.Email, label, value);
        page.Gap(8);
        page.Write("Documents", label, Margin);
        if (details.Versions.Count == 0)
        {
            page.Write(NoDocuments, value, Margin);
        }

        foreach (var version in details.Versions)
        {
            page.Row("Document", $"{version.Title} (version {version.Version}). SHA-256 {version.PdfSha256}. {Outcome(version)}", label, value);
        }

        page.Gap(8);
        page.Write("Declaration", label, Margin);
        page.Write(details.Versions.Count == 0 ? DeclarationWithoutDocuments : Declaration, value, Margin);
        page.Gap(8);
        page.Row("Signed at (UTC)", details.SignedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture), label, value);
        page.Row("Signed at (New Zealand)", WorkCalendar.FormatNz(details.SignedAt), label, value);
        page.Row("IP address", details.IpAddress, label, value);
        page.Row("User agent", details.UserAgent, label, value);
        page.Row("Signature method", details.Method.ToString(), label, value);
        page.Need(110);
        CertificatePage.DrawSignature(
            page.Graphics, label, details.Method, details.DrawnPng, details.TypedName ?? details.LegalFullName, new XPoint(Margin, page.Y + 8));

        page.Dispose();
        using var result = new MemoryStream();
        document.Save(result);
        return result.ToArray();
    }

    /// <summary>The outcome sentence of one version; one definition for the PDF and for what tests look for.</summary>
    public static string Outcome(AcknowledgedVersion version) => version.Completion == HsCompletion.QuizPassed
        ? $"Quiz passed at {Moment(version.CompletedAt)} after {version.Attempts} {(version.Attempts == 1 ? "attempt" : "attempts")}."
        : $"Read confirmed at {Moment(version.CompletedAt)}.";

    private static string Moment(DateTimeOffset at) =>
        $"{at.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture)} / {WorkCalendar.FormatNz(at)}";

    /// <summary>Top-down text layout that starts a new page when the next block would not fit.</summary>
    private sealed class Pager : IDisposable
    {
        private readonly PdfDocument _document;
        private PdfPage _page;

        public Pager(PdfDocument document)
        {
            _document = document;
            _page = document.AddPage();
            Graphics = XGraphics.FromPdfPage(_page);
            Y = Margin + 16;
        }

        public XGraphics Graphics { get; private set; }

        public double Y { get; private set; }

        public void Gap(double points) => Y += points;

        public void Need(double height)
        {
            if (Y + height <= _page.Height.Point - Margin)
            {
                return;
            }

            Graphics.Dispose();
            _page = _document.AddPage();
            Graphics = XGraphics.FromPdfPage(_page);
            Y = Margin + 16;
        }

        public void Write(string text, XFont font, double x)
        {
            foreach (var line in TextLayout.Wrap(Graphics, font, text, _page.Width.Point - x - Margin))
            {
                Need(font.Height);
                Graphics.DrawString(line, font, XBrushes.Black, new XPoint(x, Y), TextLayout.Baseline);
                Y += font.Height;
            }
        }

        public void Row(string label, string text, XFont labelFont, XFont valueFont)
        {
            var lines = TextLayout.Wrap(Graphics, valueFont, text, _page.Width.Point - (2 * Margin) - LabelWidth);
            // A label is short; it wraps in its own column rather than run into the value.
            var labelLines = TextLayout.Wrap(Graphics, labelFont, label, LabelWidth - 6);
            Need(Math.Max(valueFont.Height * lines.Count, labelFont.Height * labelLines.Count));
            var rowY = Y;
            foreach (var line in labelLines)
            {
                Graphics.DrawString(line, labelFont, XBrushes.Black, new XPoint(Margin, rowY), TextLayout.Baseline);
                rowY += labelFont.Height;
            }

            foreach (var line in lines)
            {
                Graphics.DrawString(line, valueFont, XBrushes.Black, new XPoint(Margin + LabelWidth, Y), TextLayout.Baseline);
                Y += valueFont.Height;
            }

            Y = Math.Max(Y, rowY) + 6;
        }

        public void Dispose() => Graphics.Dispose();
    }
}
