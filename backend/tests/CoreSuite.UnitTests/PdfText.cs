using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;

namespace CoreSuite.UnitTests;

/// <summary>Reads the text a PDF draws, one string per <c>Tj</c> operator, page by page (no extra package).</summary>
internal static class PdfText
{
    public static PdfDocument Open(byte[] pdf) => PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);

    public static List<string> Lines(PdfPage page)
    {
        var lines = new List<string>();
        Collect(ContentReader.ReadContent(page), lines);
        return lines;
    }

    /// <summary>Everything the page draws, lines joined by a space.</summary>
    public static string Text(PdfPage page) => string.Join(' ', Lines(page));

    /// <summary>Whether the page draws an image (the drawn signature).</summary>
    public static bool HasImage(PdfPage page) =>
        page.Resources.Elements.GetDictionary("/XObject") is { } objects && objects.Elements.Count > 0;

    private static void Collect(CObject item, List<string> lines)
    {
        switch (item)
        {
            case CSequence sequence:
                foreach (var child in sequence)
                {
                    Collect(child, lines);
                }

                break;
            case COperator { OpCode.Name: "Tj" } op:
                lines.AddRange(op.Operands.OfType<CString>().Select(text => text.Value));
                break;
        }
    }
}
