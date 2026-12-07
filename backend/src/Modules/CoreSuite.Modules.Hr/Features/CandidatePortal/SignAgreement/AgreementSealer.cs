using CoreSuite.Modules.Hr.Contracts;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>What the Certificate of Completion states about one signing.</summary>
internal sealed record SealDetails(
    Guid ContractId,
    string AgreementTitle,
    string LegalFullName,
    string Email,
    DateTimeOffset SignedAt,
    string IpAddress,
    string UserAgent,
    SignatureMethod Method,
    string? TypedName,
    byte[]? DrawnPng,
    string UnsignedSha256);

/// <summary>
/// Seals an agreement in memory: every page of the unsigned PDF gets a footer naming the signer, and a Certificate of
/// Completion page is appended. Bytes in, bytes out, no I/O; any failure throws, before the caller has written anything.
/// </summary>
internal static class AgreementSealer
{
    private const double FooterFontSize = 7;
    private const double FooterMargin = 24;

    public static byte[] Seal(byte[] unsignedPdf, SealDetails details)
    {
        LiberationFontResolver.EnsureRegistered();
        using var source = new MemoryStream(unsignedPdf);
        using var input = PdfReader.Open(source, PdfDocumentOpenMode.Import);
        using var output = new PdfDocument();
        output.Info.Title = details.AgreementTitle;
        // Pages are copied one by one: link annotations and form fields are not guaranteed to survive the import. That is
        // acceptable here because the input is the PDF a converter made from a merged .docx, which has neither that matters.
        foreach (PdfPage imported in input.Pages)
        {
            StampFooter(output.AddPage(imported), details);
        }

        CertificatePage.Draw(output.AddPage(), details);

        using var result = new MemoryStream();
        output.Save(result);
        return result.ToArray();
    }

    /// <summary>The footer sentence of one page; one definition for the stamp and for what tests look for.</summary>
    public static string FooterText(SealDetails details) =>
        $"Signed electronically by {details.LegalFullName} on {WorkCalendar.FormatNzDate(details.SignedAt)}, see Certificate of Completion";

    private static void StampFooter(PdfPage page, SealDetails details)
    {
        using var graphics = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
        var font = new XFont(LiberationFontResolver.FamilyName, FooterFontSize, XFontStyleEx.Regular);
        var width = page.Width.Point - (2 * FooterMargin);
        // A long legal name wraps instead of running off the page; the last line sits FooterMargin above the edge.
        var lines = TextLayout.Wrap(graphics, font, FooterText(details), width);
        var y = page.Height.Point - FooterMargin - (font.Height * (lines.Count - 1));
        foreach (var line in lines)
        {
            graphics.DrawString(line, font, XBrushes.DimGray, new XPoint(FooterMargin, y), TextLayout.Baseline);
            y += font.Height;
        }
    }
}
