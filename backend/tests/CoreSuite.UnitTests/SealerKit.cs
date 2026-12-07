using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.TestSupport;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace CoreSuite.UnitTests;

/// <summary>Builds the inputs of the sealer and signature tests: a PDF with some pages, PNGs, and the details of a signing.</summary>
internal static class SealerKit
{
    public static readonly DateTimeOffset SignedAt = new(2026, 12, 8, 1, 5, 9, TimeSpan.Zero);

    public static byte[] UnsignedPdf(int pages)
    {
        LiberationFontResolver.EnsureRegistered();
        using var document = new PdfDocument();
        for (var number = 1; number <= pages; number++)
        {
            using var graphics = XGraphics.FromPdfPage(document.AddPage());
            graphics.DrawString($"Agreement page {number}", new XFont(LiberationFontResolver.FamilyName, 12), XBrushes.Black, new XPoint(72, 100));
        }

        using var stream = new MemoryStream();
        document.Save(stream);
        return stream.ToArray();
    }

    public static SealDetails Details(
        SignatureMethod method = SignatureMethod.Typed, string legalName = "Jane Mary Doe", string userAgent = "Mozilla/5.0 Test", byte[]? png = null) => new(
            Guid.Parse("0197a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b"), "Individual Employment Agreement", legalName, "jane@example.com", SignedAt,
            "203.0.113.7", userAgent, method, method == SignatureMethod.Typed ? legalName : null, method == SignatureMethod.Drawn ? png ?? PngKit.Png(40, 20, stroke: true) : null,
            new string('a', 64));
}
