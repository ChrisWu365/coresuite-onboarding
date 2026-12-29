using CoreSuite.Modules.Hr.ContractTemplates;

namespace CoreSuite.UnitTests;

/// <summary>The upload error names the unknown tags, but a small file must not buy a huge answer.</summary>
public class MergeTagsAnswerSizeTests
{
    private const string Mandatory = "{{legal_full_name}} {{job_role}} {{hourly_rate}} ";

    private static string Message(string tags) => MergeTags.Check(MergeTags.Scan(Mandatory + tags))!.Message;

    [Fact]
    public void A_long_unknown_name_is_cut_after_50_characters()
    {
        var message = Message("{{" + new string('a', 1_000_000) + "}} {{" + new string('b', 50) + "}}");

        Assert.Equal($"Unknown tags: {{{{{new string('a', 50)}…}}}}, {{{{{new string('b', 50)}}}}}.", message);
    }

    [Fact]
    public void A_cut_never_splits_a_character()
    {
        var message = Message("{{" + new string('a', 49) + "\U0001F600tail}}");

        Assert.Equal($"Unknown tags: {{{{{new string('a', 49)}…}}}}.", message);
    }

    [Fact]
    public void Only_10_unknown_tags_are_named_and_the_rest_counted()
    {
        var message = Message(string.Concat(Enumerable.Range(1, 13).Select(number => $"{{{{t{number}}}}}")));

        var named = string.Join(", ", Enumerable.Range(1, 10).Select(number => $"{{{{t{number}}}}}"));
        Assert.Equal($"Unknown tags: {named} and 3 more.", message);
    }
}
