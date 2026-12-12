using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>One heading of a sample file and the placeholder paragraphs under it.</summary>
internal sealed record SampleSection(string Heading, params string[] Paragraphs);

/// <summary>
/// Writes a small plain <c>.docx</c> (no macros, no external links, so it passes <see cref="DocxUploadRules"/>): a title,
/// the sample marker as the first paragraph and in the page header, then headings with paragraphs. No binary file lives in the repository.
/// </summary>
internal static class SampleDocxBuilder
{
    private const string TitleSize = "40";
    private const string HeadingSize = "28";

    public static byte[] Build(string title, string marker, IEnumerable<SampleSection> sections)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            var header = main.AddNewPart<HeaderPart>();
            header.Header = new Header(Line(marker, bold: true));

            var body = new Body();
            body.Append(Line(marker, bold: true));
            body.Append(Line(title, bold: true, size: TitleSize));
            foreach (var section in sections)
            {
                body.Append(Line(section.Heading, bold: true, size: HeadingSize));
                foreach (var paragraph in section.Paragraphs)
                {
                    body.Append(Line(paragraph));
                }
            }

            body.Append(new SectionProperties(new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(header) }));
            main.Document = new Document(body);
            main.Document.Save();
            header.Header.Save();
        }

        return stream.ToArray();
    }

    private static Paragraph Line(string text, bool bold = false, string? size = null)
    {
        var properties = new RunProperties();
        if (bold)
        {
            properties.Append(new Bold());
        }

        if (size is not null)
        {
            properties.Append(new FontSize { Val = size });
        }

        return new Paragraph(new Run(properties, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
    }
}
