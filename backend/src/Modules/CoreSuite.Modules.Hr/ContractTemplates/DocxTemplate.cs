using System.Xml;
using CoreSuite.Modules.Hr.Features.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml;
using static CoreSuite.Modules.Hr.Features.Documents.PackageReading;

namespace CoreSuite.Modules.Hr.ContractTemplates;

/// <summary>The file is not a Word document this code can read (damaged package or XML).</summary>
internal sealed class DocxUnreadableException(Exception inner) : Exception("The file is not a readable Word document.", inner);

/// <summary>
/// Reads and merges the <c>{{tags}}</c> of a Word file. Word splits text into runs wherever formatting, spell-check or
/// revision markup changes, so a tag is found in the joined text of a paragraph (body, tables, text boxes, headers and
/// footers), not in single runs. Merging writes the whole replacement into the run where the tag starts and removes
/// the rest of the tag from the following runs, so the surrounding formatting stays.
/// </summary>
internal static class DocxTemplate
{
    /// <summary>
    /// Checks every part that is parsed here (<see cref="OfficeXmlGuard"/>), for the upload rules; throws
    /// <see cref="XmlException"/> to refuse. Where the library cannot open the file or follow a relationship, the reader of
    /// the tags stops at the same place, so nothing behind it gets parsed, and it reports the file.
    /// </summary>
    public static void CheckParts(Stream docx)
    {
        try
        {
            using var document = Open(docx, isEditable: false);
            if (Step(() => document.MainDocumentPart) is { } main)
            {
                var budget = new XmlBudget(XmlLimits.Word);
                foreach (var part in ParsedParts(main))
                {
                    Check(budget, part);
                }
            }
        }
        catch (PackageUnreadableException)
        {
            // Nothing to add here.
        }
    }

    private static WordprocessingDocument Open(Stream docx, bool isEditable) =>
        Step(() => WordprocessingDocument.Open(docx, isEditable));

    // In the order they are parsed, and lazily: the body is checked before a header is looked for. Several relationships
    // may point at one part, which is one tree and is read once.
    private static IEnumerable<OpenXmlPart> ParsedParts(MainDocumentPart main)
    {
        yield return main;
        foreach (var header in Step(() => main.HeaderParts.Distinct().ToList()))
        {
            yield return header;
        }

        foreach (var footer in Step(() => main.FooterParts.Distinct().ToList()))
        {
            yield return footer;
        }
    }

    // Also when a stored file is read again: it may have been uploaded before these limits.
    private static void Check(XmlBudget budget, OpenXmlPart part) =>
        budget.Check(() => Step(() => part.GetStream(FileMode.Open, FileAccess.Read)));

    /// <summary>Every tag and broken brace pair of the file, in document order. Throws <see cref="DocxUnreadableException"/>.</summary>
    public static IReadOnlyList<TagToken> ReadTokens(Stream docx)
    {
        ArgumentNullException.ThrowIfNull(docx);
        try
        {
            using var document = Open(docx, isEditable: false);
            var tags = new TagAllowance();
            return Roots(document).SelectMany(DocxParagraphs.Of)
                .SelectMany(texts => tags.Read(DocxParagraphs.Joined(texts))).ToList();
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            throw new DocxUnreadableException(exception);
        }
    }

    /// <summary>The text of every paragraph (body first, then headers and footers), runs joined as in <see cref="ReadTokens"/>. Throws <see cref="DocxUnreadableException"/>.</summary>
    public static IReadOnlyList<string> ReadText(Stream docx)
    {
        ArgumentNullException.ThrowIfNull(docx);
        try
        {
            using var document = Open(docx, isEditable: false);
            return Roots(document).SelectMany(DocxParagraphs.Of).Select(DocxParagraphs.Joined).ToList();
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            throw new DocxUnreadableException(exception);
        }
    }

    /// <summary>
    /// Returns a copy of the file with every tag replaced by its value from <paramref name="values"/>. A tag without a
    /// value, or a broken brace pair, throws <see cref="InvalidOperationException"/>: a half-merged agreement must never
    /// be produced silently.
    /// </summary>
    public static byte[] Merge(Stream docx, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(docx);
        ArgumentNullException.ThrowIfNull(values);
        using var copy = new MemoryStream();
        docx.CopyTo(copy);
        try
        {
            using (var document = Open(copy, isEditable: true))
            {
                var tags = new TagAllowance();
                foreach (var texts in Roots(document).SelectMany(DocxParagraphs.Of))
                {
                    DocxParagraphs.Merge(texts, tags.Read(DocxParagraphs.Joined(texts)), values);
                }
            }

            return copy.ToArray();
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            throw new DocxUnreadableException(exception);
        }
    }

    // What a step of the library reports, or the check of a part, or the reading of the XML.
    private static bool IsUnreadable(Exception exception) =>
        exception is PackageUnreadableException or OpenXmlPackageException or XmlException or InvalidDataException or FileFormatException;

    private static IEnumerable<OpenXmlElement> Roots(WordprocessingDocument document)
    {
        var main = Step(() => document.MainDocumentPart)
            ?? throw new DocxUnreadableException(new InvalidDataException("No main document part."));
        var budget = new XmlBudget(XmlLimits.Word);
        foreach (var part in ParsedParts(main))
        {
            Check(budget, part);
            var root = Step<OpenXmlElement?>(() => part switch
            {
                MainDocumentPart body => body.Document,
                HeaderPart header => header.Header,
                FooterPart footer => footer.Footer,
                _ => null,
            });
            if (root is not null)
            {
                yield return root;
            }
        }
    }
}
