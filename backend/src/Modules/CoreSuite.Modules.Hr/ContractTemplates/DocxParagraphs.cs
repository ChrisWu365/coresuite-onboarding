using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace CoreSuite.Modules.Hr.ContractTemplates;

/// <summary>
/// How many more tags and broken brace pairs one file may hold, over all its paragraphs. Far beyond any contract; each
/// is held as a token, and a merge writes a value for each, so a small file of braces would take hundreds of megabytes.
/// </summary>
internal sealed class TagAllowance
{
    public const int MaxTags = 10_000;

    private int _left = MaxTags;

    /// <summary>The tokens of one paragraph's text. Throws <see cref="DocxUnreadableException"/> when the file holds too many.</summary>
    public IReadOnlyList<TagToken> Read(string text)
    {
        var tokens = MergeTags.Tokens(text).Take(_left + 1).ToList();
        _left -= tokens.Count;
        return _left < 0 ? throw new DocxUnreadableException(new InvalidDataException("Too many tags.")) : tokens;
    }
}

/// <summary>The paragraphs of one part as their text elements, and the merge of one paragraph.</summary>
internal static class DocxParagraphs
{
    // The text elements of each paragraph, in the order of the paragraphs. A text box inside a paragraph holds paragraphs of
    // its own, which are handled on their own. Deleted text (w:delText) is another element type and is not part of what a
    // reader sees. One walk over the tree: asking each paragraph for its descendants walks a text box again for every
    // paragraph around it.
    public static List<List<Text>> Of(OpenXmlElement root)
    {
        var owned = new Dictionary<Paragraph, List<Text>>();
        var paragraphs = new List<List<Text>>();
        foreach (var element in root.Descendants())
        {
            if (element is Paragraph paragraph)
            {
                var texts = new List<Text>();
                owned.Add(paragraph, texts);
                paragraphs.Add(texts);
            }
            else if (element is Text text && text.Ancestors<Paragraph>().FirstOrDefault() is { } own)
            {
                owned[own].Add(text);
            }
        }

        return paragraphs;
    }

    public static string Joined(List<Text> texts) => string.Concat(texts.Select(text => text.Text));

    /// <summary>Replaces the paragraph's <paramref name="tokens"/> (scanned from <see cref="Joined"/>) with their values.</summary>
    public static void Merge(List<Text> texts, IReadOnlyList<TagToken> tokens, IReadOnlyDictionary<string, string> values)
    {
        if (tokens.Count == 0)
        {
            return;
        }

        if (tokens.Any(token => token.Problem != TagProblem.None))
        {
            throw new InvalidOperationException("The template has a malformed tag.");
        }

        var replacements = tokens.Select(token => values.TryGetValue(token.Name, out var value)
                ? value
                : throw new InvalidOperationException($"No value for the tag '{token.Name}'."))
            .ToList();

        // The tokens are in text order and do not overlap, so one index walks them alongside the characters.
        var (offset, next) = (0, 0);
        foreach (var text in texts)
        {
            var original = text.Text;
            var rewritten = new StringBuilder();
            for (var index = 0; index < original.Length; index++)
            {
                var position = offset + index;
                while (next < tokens.Count && position >= tokens[next].Start + tokens[next].Length)
                {
                    next++;
                }

                if (next == tokens.Count || position < tokens[next].Start)
                {
                    rewritten.Append(original[index]);
                }
                else if (position == tokens[next].Start)
                {
                    rewritten.Append(replacements[next]);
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
}
