using CoreSuite.Modules.Hr.ContractTemplates;
using CsCheck;
using static CoreSuite.UnitTests.DocxFixtures;

namespace CoreSuite.UnitTests;

/// <summary>Scanning and merging take time in proportion to the text; a file of a few kilobytes must not hold the API for minutes.</summary>
public class MergeTagsScanTests
{
    private const int Characters = 1_000_000;

    // Generous on purpose: the linear code needs well under a second, the quadratic one needed from ten seconds to minutes.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    // The first scanner, kept as the definition of what a tag is: simple, and quadratic on long runs of one brace pair.
    private static List<TagToken> Reference(string text)
    {
        var tokens = new List<TagToken>();
        var position = 0;
        while (position < text.Length)
        {
            var open = text.IndexOf("{{", position, StringComparison.Ordinal);
            var close = text.IndexOf("}}", position, StringComparison.Ordinal);
            if (close >= 0 && (open < 0 || close < open))
            {
                tokens.Add(new TagToken(close, 2, "}}", TagProblem.Stray));
                position = close + 2;
                continue;
            }

            if (open < 0)
            {
                break;
            }

            var end = text.IndexOf("}}", open + 2, StringComparison.Ordinal);
            var nextOpen = text.IndexOf("{{", open + 2, StringComparison.Ordinal);
            if (end < 0 || (nextOpen >= 0 && nextOpen < end))
            {
                tokens.Add(new TagToken(open, 2, "{{", TagProblem.Unclosed));
                position = open + 2;
                continue;
            }

            var name = text[(open + 2)..end].Trim();
            tokens.Add(new TagToken(open, end + 2 - open, name, name.Length == 0 ? TagProblem.Empty : TagProblem.None));
            position = end + 2;
        }

        return tokens;
    }

    private static T Within<T>(Func<T> work)
    {
        var task = Task.Run(work);
        Assert.True(task.Wait(Limit), $"Not finished after {Limit.TotalSeconds} s.");
        return task.Result;
    }

    [Fact]
    public void The_scanner_finds_the_same_tokens_as_the_simple_one() =>
        Gen.Char["{{{}}}ab "].Array[0, 40].Select(characters => new string(characters))
            .Sample(text => Assert.Equal(Reference(text), MergeTags.Scan(text)), iter: 20_000);

    // The stray pairs are cheaper to search again than the open ones, so their old cost only shows on a longer text.
    [Theory]
    [InlineData("{{", nameof(TagProblem.Unclosed), Characters)]
    [InlineData("}}", nameof(TagProblem.Stray), 2 * Characters)]
    public void A_long_run_of_broken_pairs_is_read_in_one_pass(string pair, string problem, int length)
    {
        var text = string.Concat(Enumerable.Repeat(pair, length / 2));

        var tokens = Within(() => MergeTags.Scan(text));

        Assert.Equal(length / 2, tokens.Count);
        Assert.All(tokens, token => Assert.Equal(problem, token.Problem.ToString()));
    }

    // The same texts in a file are far beyond the tags a file may hold, and are given up on early.
    [Theory]
    [InlineData("{{")]
    [InlineData("}}")]
    public void A_file_of_broken_pairs_is_given_up_on_without_reading_them_all(string pair)
    {
        var content = Docx(Runs(string.Concat(Enumerable.Repeat(pair, Characters / 2))));

        var refused = Within(() => Record.Exception(() => DocxTemplate.ReadTokens(new MemoryStream(content))));

        Assert.IsType<DocxUnreadableException>(refused);
    }

    // A million characters in as many tags as a file may hold: the old merge searched every tag for every character.
    [Fact]
    public void Very_many_tags_in_one_paragraph_are_merged_in_one_pass()
    {
        var tag = "{{" + new string(' ', 88) + "job_role}}";
        var content = Docx(Runs(string.Concat(Enumerable.Repeat(tag, TagAllowance.MaxTags))));
        var values = new Dictionary<string, string> { [MergeTags.JobRole] = "x" };

        var merged = Within(() => DocxTemplate.Merge(new MemoryStream(content), values));

        var text = Assert.Single(DocxTemplate.ReadText(new MemoryStream(merged)), paragraph => paragraph.Length > 0);
        Assert.Equal(new string('x', TagAllowance.MaxTags), text);
    }

    [Fact]
    public void A_text_box_keeps_its_own_text_and_the_order_of_the_paragraphs()
    {
        var box = "<w:r><w:pict><v:shape xmlns:v=\"urn:schemas-microsoft-com:vml\"><v:textbox><w:txbxContent>"
            + Runs("in {{job_", "role}} box") + "</w:txbxContent></v:textbox></v:shape></w:pict></w:r>";
        var content = Docx(Paragraph(Run("before {{hourly_"), box, Run("rate}} after")) + Runs("next"));

        var text = DocxTemplate.ReadText(new MemoryStream(content));

        Assert.Equal(["before {{hourly_rate}} after", "in {{job_role}} box", "next"], text);
    }
}
