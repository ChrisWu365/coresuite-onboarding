using System.Text;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using DocumentFormat.OpenXml;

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
    /// <summary>Every tag and broken brace pair of the file, in document order. Throws <see cref="DocxUnreadableException"/>.</summary>
    public static IReadOnlyList<TagToken> ReadTokens(Stream docx)
    {
        ArgumentNullException.ThrowIfNull(docx);
        try
        {
            using var document = WordprocessingDocument.Open(docx, isEditable: false);
            return Roots(document).SelectMany(root => Paragraphs(root))
                .SelectMany(paragraph => MergeTags.Scan(JoinedText(paragraph))).ToList();
        }
        catch (Exception exception) when (IsUnreadable(exception) || IsDanglingPart(exception))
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
            using var document = WordprocessingDocument.Open(docx, isEditable: false);
            return Roots(document).SelectMany(root => Paragraphs(root)).Select(JoinedText).ToList();
        }
        catch (Exception exception) when (IsUnreadable(exception) || IsDanglingPart(exception))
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
            using (var document = WordprocessingDocument.Open(copy, isEditable: true))
            {
                foreach (var paragraph in Roots(document).SelectMany(root => Paragraphs(root)))
                {
                    MergeParagraph(paragraph, values);
                }
            }

            return copy.ToArray();
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            throw new DocxUnreadableException(exception);
        }
    }

    // The SDK reports a relationship whose target part is missing from the package as an InvalidOperationException
    // while reading (matched by the assembly that threw it, so a bug of ours stays a bug). Merge raises its own InvalidOperationException for a missing value, so only the read paths use this.
    private static bool IsDanglingPart(Exception exception) =>
        exception is InvalidOperationException && exception.TargetSite?.DeclaringType?.Assembly == typeof(OpenXmlPart).Assembly;

    private static bool IsUnreadable(Exception exception) =>
        exception is OpenXmlPackageException or XmlException or InvalidDataException or FileFormatException;

    private static IEnumerable<OpenXmlElement> Roots(WordprocessingDocument document)
    {
        var main = document.MainDocumentPart ?? throw new DocxUnreadableException(new InvalidDataException("No main document part."));
        if (main.Document is { } body)
        {
            yield return body;
        }

        foreach (var header in main.HeaderParts)
        {
            if (header.Header is { } root)
            {
                yield return root;
            }
        }

        foreach (var footer in main.FooterParts)
        {
            if (footer.Footer is { } root)
            {
                yield return root;
            }
        }
    }

    private static IEnumerable<Paragraph> Paragraphs(OpenXmlElement root) => root.Descendants<Paragraph>();

    // The paragraph's own text: a text box inside it holds paragraphs of its own, which are handled on their own.
    // Deleted text (w:delText) is another element type and is not part of what a reader sees.
    private static List<Text> OwnTexts(Paragraph paragraph) =>
        paragraph.Descendants<Text>().Where(text => ReferenceEquals(text.Ancestors<Paragraph>().First(), paragraph)).ToList();

    private static string JoinedText(Paragraph paragraph) => string.Concat(OwnTexts(paragraph).Select(text => text.Text));

    private static void MergeParagraph(Paragraph paragraph, IReadOnlyDictionary<string, string> values)
    {
        var texts = OwnTexts(paragraph);
        var joined = string.Concat(texts.Select(text => text.Text));
        var tokens = MergeTags.Scan(joined);
        if (tokens.Count == 0)
        {
            return;
        }

        if (tokens.Any(token => token.Problem != TagProblem.None))
        {
            throw new InvalidOperationException("The template has a malformed tag.");
        }

        var replacements = tokens.ToDictionary(
            token => token.Start,
            token => values.TryGetValue(token.Name, out var value)
                ? value
                : throw new InvalidOperationException($"No value for the tag '{token.Name}'."));

        var offset = 0;
        foreach (var text in texts)
        {
            var original = text.Text;
            var rewritten = new StringBuilder();
            for (var index = 0; index < original.Length; index++)
            {
                var position = offset + index;
                if (replacements.TryGetValue(position, out var replacement))
                {
                    rewritten.Append(replacement);
                }

                if (!InsideTag(position, tokens))
                {
                    rewritten.Append(original[index]);
                }
            }

            offset += original.Length;
            var merged = rewritten.ToString();
            if (merged != original)
            {
                text.Text = merged;
                // Without this Word drops leading and trailing spaces of the new text.
                text.Space = SpaceProcessingModeValues.Preserve;
            }
        }
    }

    private static bool InsideTag(int position, IReadOnlyList<TagToken> tokens) =>
        tokens.Any(token => position >= token.Start && position < token.Start + token.Length);
}
