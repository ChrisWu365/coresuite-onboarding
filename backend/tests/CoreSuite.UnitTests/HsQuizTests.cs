using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using CsCheck;

namespace CoreSuite.UnitTests;

/// <summary>The quiz rules of AC-15.6 and where they apply (AC-15.7, AC-15.8).</summary>
public class HsQuizTests
{
    private static readonly DateTimeOffset Now = new(2027, 6, 15, 12, 30, 0, TimeSpan.Zero);

    private static HsQuizQuestion Question(string text = "Where is the exit?", string[]? options = null, int correct = 0) =>
        new(text, options ?? ["Left", "Right"], correct);

    private static List<HsQuizQuestion> Questions(int count) =>
        Enumerable.Range(1, count).Select(number => Question($"Question {number}?")).ToList();

    private static string ErrorOf(IReadOnlyList<HsQuizQuestion> questions)
    {
        var result = HsQuiz.Create(questions);
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorKind.Validation, result.Error.Kind);
        Assert.Equal("quiz", result.Error.Field);
        Assert.Equal("quiz_invalid", result.Error.Code);
        return result.Error.Message;
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [Trait("AC", "AC-15.6")]
    public void Three_to_five_questions_are_accepted_in_order(int count)
    {
        var result = HsQuiz.Create(Questions(count));

        Assert.True(result.IsSuccess);
        Assert.Equal(Enumerable.Range(1, count).Select(number => $"Question {number}?"), result.Value.Questions.Select(question => question.Text));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(6)]
    [Trait("AC", "AC-15.6")]
    public void Fewer_than_three_or_more_than_five_questions_are_refused(int count) =>
        Assert.Equal("A quiz needs 3 to 5 questions.", ErrorOf(Questions(count)));

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void Text_and_options_are_trimmed()
    {
        var questions = Questions(3);
        questions[1] = Question("  Padded?  ", ["  Yes ", "No  "], 1);

        var stored = HsQuiz.Create(questions).Value.Questions[1];

        Assert.Equal("Padded?", stored.Text);
        Assert.Equal(["Yes", "No"], stored.Options);
        Assert.Equal(1, stored.CorrectOptionIndex);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("AC", "AC-15.6")]
    public void A_blank_question_text_is_refused_and_names_the_question(string text)
    {
        var questions = Questions(3);
        questions[1] = Question(text);

        Assert.Equal("Question 2: the question text is required.", ErrorOf(questions));
    }

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void Text_accepts_500_characters_after_trimming_and_refuses_501()
    {
        var questions = Questions(3);
        questions[2] = Question($"  {new string('q', 500)}  ");
        Assert.True(HsQuiz.Create(questions).IsSuccess);

        questions[2] = Question(new string('q', 501));

        Assert.Equal("Question 3: the question text must be at most 500 characters.", ErrorOf(questions));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    [Trait("AC", "AC-15.6")]
    public void A_question_needs_two_to_five_options(int count)
    {
        var questions = Questions(3);
        questions[0] = Question(options: Enumerable.Range(1, count).Select(number => $"Option {number}").ToArray());

        Assert.Equal("Question 1: needs 2 to 5 options.", ErrorOf(questions));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [Trait("AC", "AC-15.6")]
    public void Two_and_five_options_are_accepted(int count)
    {
        var questions = Questions(3);
        questions[0] = Question(options: Enumerable.Range(1, count).Select(number => $"Option {number}").ToArray());

        Assert.True(HsQuiz.Create(questions).IsSuccess);
    }

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void An_empty_option_is_refused_and_names_question_and_option()
    {
        var questions = Questions(3);
        questions[1] = Question(options: ["Left", "  "]);

        Assert.Equal("Question 2: option 2 is required.", ErrorOf(questions));
    }

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void An_option_accepts_200_characters_and_refuses_201()
    {
        var questions = Questions(3);
        questions[0] = Question(options: [new string('o', 200), "Other"]);
        Assert.True(HsQuiz.Create(questions).IsSuccess);

        questions[0] = Question(options: [new string('o', 201), "Other"]);

        Assert.Equal("Question 1: option 1 must be at most 200 characters.", ErrorOf(questions));
    }

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void Options_must_differ_ignoring_case_and_padding()
    {
        var questions = Questions(3);
        questions[2] = Question(options: ["Left", "Right", " LEFT "]);

        Assert.Equal("Question 3: the options must all be different.", ErrorOf(questions));
    }

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void The_same_option_in_two_different_questions_is_fine()
    {
        Assert.True(HsQuiz.Create(Questions(3)).IsSuccess);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(99)]
    [Trait("AC", "AC-15.6")]
    public void The_correct_option_must_be_one_of_the_options(int correct)
    {
        var questions = Questions(3);
        questions[1] = Question(correct: correct);

        Assert.Equal("Question 2: choose exactly one correct option.", ErrorOf(questions));
    }

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void A_valid_quiz_is_accepted_for_any_question_count_text_and_correct_index()
    {
        var question = Gen.Select(Gen.Int[2, 5], Gen.String[Gen.Char.AlphaNumeric, 1, 20].Select(text => " " + text + " "))
            .SelectMany((optionCount, text) => Gen.Int[0, optionCount - 1].Select(correct => Question(
                text, Enumerable.Range(0, optionCount).Select(index => $"option {index}").ToArray(), correct)));

        Gen.Int[3, 5].SelectMany(count => question.List[count, count]).Sample(questions =>
        {
            var result = HsQuiz.Create(questions);

            Assert.True(result.IsSuccess);
            Assert.All(result.Value.Questions, stored =>
            {
                Assert.Equal(stored.Text.Trim(), stored.Text);
                Assert.InRange(stored.CorrectOptionIndex, 0, stored.Options.Count - 1);
            });
        }, iter: 1000);
    }

    [Fact]
    [Trait("AC", "AC-15.6")]
    public void A_quiz_with_any_out_of_range_count_or_index_is_refused()
    {
        Gen.Select(Gen.Int[0, 8], Gen.Int[-5, 9]).Sample((count, correct) =>
        {
            var questions = Questions(count);
            if (count > 0)
            {
                questions[0] = Question(correct: correct);
            }

            var valid = count is >= 3 and <= 5 && (count == 0 || correct is 0 or 1);
            Assert.Equal(valid, HsQuiz.Create(questions).IsSuccess);
        }, iter: 1000);
    }

    [Fact]
    [Trait("AC", "AC-15.7")]
    public void A_mandatory_document_refuses_a_version_without_a_quiz_on_create_and_publish()
    {
        var create = Assert.Throws<DomainException>(
            () => HsDocument.Create("Title", null, true, Guid.NewGuid(), null, HsSourceFormat.Pdf, Now));
        var document = HsDocument.Create("Title", null, true, Guid.NewGuid(), Quiz(), HsSourceFormat.Pdf, Now).Document;
        var publish = Assert.Throws<DomainException>(() => document.PublishVersion(Guid.NewGuid(), null, HsSourceFormat.Pdf, Now));
        var check = Assert.Throws<DomainException>(() => document.EnsureCanPublish(null));

        Assert.Equal(HsDocument.QuizRequired, create.Error);
        Assert.Equal(HsDocument.QuizRequired, publish.Error);
        Assert.Equal(HsDocument.QuizRequired, check.Error);
        Assert.Equal(1, document.CurrentVersion);
    }

    [Fact]
    [Trait("AC", "AC-15.7")]
    public void An_optional_document_accepts_a_version_without_a_quiz()
    {
        var (document, first) = HsDocument.Create("Title", null, false, Guid.NewGuid(), null, HsSourceFormat.Pdf, Now);

        var second = document.PublishVersion(Guid.NewGuid(), null, HsSourceFormat.Word, Now);

        Assert.Null(first.Quiz);
        Assert.Null(second.Quiz);
        Assert.Equal(HsSourceFormat.Word, second.SourceFormat);
    }

    [Fact]
    [Trait("AC", "AC-15.5")]
    public void Each_version_keeps_the_quiz_and_source_format_it_was_published_with()
    {
        var quiz = Quiz();
        var (document, first) = HsDocument.Create("Title", null, true, Guid.NewGuid(), quiz, HsSourceFormat.Word, Now);
        var newer = Quiz();

        var second = document.PublishVersion(Guid.NewGuid(), newer, HsSourceFormat.Pdf, Now);

        Assert.Same(quiz, first.Quiz);
        Assert.Equal(HsSourceFormat.Word, first.SourceFormat);
        Assert.Same(newer, second.Quiz);
        Assert.Equal(HsSourceFormat.Pdf, second.SourceFormat);
    }

    [Fact]
    [Trait("AC", "AC-15.8")]
    public void A_version_exposes_no_way_to_change_its_quiz()
    {
        var properties = new[] { typeof(HsDocumentVersion).GetProperty(nameof(HsDocumentVersion.Quiz))!, typeof(HsDocumentVersion).GetProperty(nameof(HsDocumentVersion.SourceFormat))! };

        Assert.All(properties, property => Assert.False(property.SetMethod!.IsPublic));
        Assert.DoesNotContain(typeof(HsDocumentVersion).GetMethods().Where(method => method.IsPublic && !method.IsSpecialName && method.DeclaringType == typeof(HsDocumentVersion)),
            method => method.Name.Contains("Quiz", StringComparison.Ordinal));
    }

    private static HsQuiz Quiz() => HsQuiz.Create(Questions(3)).Value;
}
