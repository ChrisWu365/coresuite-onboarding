using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The tag scanner, the template check and the sample values of a preview.</summary>
public class MergeTagsTests
{
    private static string[] Names(string text) => MergeTags.Scan(text).Select(token => token.Name).ToArray();

    [Fact]
    [Trait("AC", "AC-12.5")]
    public void A_tag_is_found_with_its_position_and_spaces_inside_the_braces_are_ignored()
    {
        var tokens = MergeTags.Scan("Dear {{ legal_full_name }}, hi");

        var token = Assert.Single(tokens);
        Assert.Equal(("legal_full_name", 5, 21, TagProblem.None), (token.Name, token.Start, token.Length, token.Problem));
    }

    [Fact]
    [Trait("AC", "AC-12.4")]
    public void Several_tags_in_one_paragraph_are_all_found_and_a_single_brace_is_plain_text()
    {
        Assert.Equal(["job_role", "hourly_rate"], Names("{ x } {{job_role}} and {{hourly_rate}} }"));
    }

    [Theory]
    [Trait("AC", "AC-12.7")]
    [InlineData("open {{job_role", "Unclosed")]
    [InlineData("{{ a {{job_role}}", "Unclosed")]
    [InlineData("close job_role}}", "Stray")]
    [InlineData("{{job_role}} }}", "Stray")]
    [InlineData("empty {{}}", "Empty")]
    [InlineData("empty {{   }}", "Empty")]
    public void A_broken_brace_pair_is_reported_with_its_problem(string text, string expected)
    {
        Assert.Contains(MergeTags.Scan(text), token => token.Problem.ToString() == expected);
    }

    [Fact]
    [Trait("AC", "AC-12.7")]
    public void A_tag_cannot_be_spread_over_two_paragraphs()
    {
        var tokens = MergeTags.Scan("{{job_").Concat(MergeTags.Scan("role}}")).Select(token => token.Problem).ToList();

        Assert.Equal([TagProblem.Unclosed, TagProblem.Stray], tokens);
    }

    [Fact]
    [Trait("AC", "AC-12.4")]
    public void Unknown_tags_are_named_exactly_as_written_each_once()
    {
        var error = MergeTags.Check(MergeTags.Scan("{{legal_ful_name}} {{Job_Role}} {{ legal_ful_name }} {{legal_full_name}} {{job_role}} {{hourly_rate}}"));

        Assert.NotNull(error);
        Assert.Equal((ErrorKind.Validation, "file"), (error.Kind, error.Field));
        Assert.Contains("{{legal_ful_name}}", error.Message, StringComparison.Ordinal);
        Assert.Contains("{{Job_Role}}", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, error.Message.Split("{{legal_ful_name}}").Length - 1);
    }

    [Fact]
    [Trait("AC", "AC-12.6")]
    public void Every_missing_mandatory_tag_is_named()
    {
        var error = MergeTags.Check(MergeTags.Scan("{{preferred_name}} {{job_role}}"));

        Assert.NotNull(error);
        Assert.Contains("{{legal_full_name}}", error.Message, StringComparison.Ordinal);
        Assert.Contains("{{hourly_rate}}", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("{{job_role}}", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.7")]
    public void Malformed_tags_are_reported_by_kind()
    {
        var error = MergeTags.Check(MergeTags.Scan("{{legal_full_name}} {{job_role}} {{hourly_rate}} {{}} }} {{x"));

        Assert.NotNull(error);
        Assert.Contains("unclosed", error.Message, StringComparison.Ordinal);
        Assert.Contains("stray", error.Message, StringComparison.Ordinal);
        Assert.Contains("empty", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.4")]
    public void A_template_with_every_whitelisted_tag_has_no_error()
    {
        var text = string.Join(' ', MergeTags.Whitelist.Select(tag => "{{" + tag + "}}"));

        Assert.Null(MergeTags.Check(MergeTags.Scan(text)));
    }

    [Fact]
    [Trait("AC", "AC-12.9")]
    public void The_sample_has_a_value_for_exactly_the_whitelisted_tags()
    {
        Assert.Equal(MergeTags.Whitelist.Order(), MergeTags.Sample.Keys.Order());
        Assert.Equal("$23.50", MergeTags.Sample[MergeTags.HourlyRate]);
        Assert.Equal("Jane Sample Doe", MergeTags.Sample[MergeTags.LegalFullName]);
        Assert.Equal("7 December 2026", MergeTags.Sample[MergeTags.StartDate]);
    }

    [Theory]
    [Trait("AC", "AC-12.9")]
    [InlineData("0", "$0.00")]
    [InlineData("23.5", "$23.50")]
    [InlineData("1234.567", "$1234.57")]
    public void Rates_render_with_a_dollar_sign_and_two_decimals(string rate, string expected)
    {
        Assert.Equal(expected, MergeTags.FormatRate(decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    [Trait("AC", "AC-12.9")]
    public void Dates_render_as_day_month_name_year_without_a_leading_zero()
    {
        Assert.Equal("1 March 2027", MergeTags.FormatDate(new DateOnly(2027, 3, 1)));
    }
}
