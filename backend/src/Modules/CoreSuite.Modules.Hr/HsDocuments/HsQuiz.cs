using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>Whether the uploaded source of a version was a PDF or a Word document (only the PDF is stored).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HsSourceFormat>))]
public enum HsSourceFormat
{
    Pdf,
    Word,
}

/// <summary>One multiple-choice question; exactly one option is correct.</summary>
public sealed record HsQuizQuestion(string Text, IReadOnlyList<string> Options, int CorrectOptionIndex);

/// <summary>The quiz of one H&amp;S version: 3 to 5 questions, fixed when the version is published (AC-15.6, AC-15.8).</summary>
public sealed class HsQuiz
{
    public const int MinQuestions = 3;

    public const int MaxQuestions = 5;

    public const int TextMaxLength = 500;

    public const int MinOptions = 2;

    public const int MaxOptions = 5;

    public const int OptionMaxLength = 200;

    private HsQuiz(IReadOnlyList<HsQuizQuestion> questions) => Questions = questions;

    public IReadOnlyList<HsQuizQuestion> Questions { get; }

    /// <summary>
    /// Trims the texts and checks every AC-15.6 rule. The failure names the field <c>quiz</c> and, where a question is
    /// at fault, its number (counted from 1, as the admin sees it).
    /// </summary>
    public static Result<HsQuiz> Create(IReadOnlyList<HsQuizQuestion> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);
        if (questions.Count is < MinQuestions or > MaxQuestions)
        {
            return Fail($"A quiz needs {MinQuestions} to {MaxQuestions} questions.");
        }

        var clean = new List<HsQuizQuestion>(questions.Count);
        for (var index = 0; index < questions.Count; index++)
        {
            var checkedQuestion = Check(questions[index], index + 1);
            if (checkedQuestion.IsFailure)
            {
                return Result.Failure<HsQuiz>(checkedQuestion.Error);
            }

            clean.Add(checkedQuestion.Value);
        }

        return Result.Success(new HsQuiz(clean));
    }

    /// <summary>Rebuilds a stored quiz without validating it again.</summary>
    internal static HsQuiz Restore(IReadOnlyList<HsQuizQuestion> questions) => new(questions);

    private static Result<HsQuizQuestion> Check(HsQuizQuestion question, int number)
    {
        var text = question.Text?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return FailQuestion($"Question {number}: the question text is required.");
        }

        if (text.Length > TextMaxLength)
        {
            return FailQuestion($"Question {number}: the question text must be at most {TextMaxLength} characters.");
        }

        var options = question.Options ?? [];
        if (options.Count is < MinOptions or > MaxOptions)
        {
            return FailQuestion($"Question {number}: needs {MinOptions} to {MaxOptions} options.");
        }

        var trimmed = new List<string>(options.Count);
        for (var index = 0; index < options.Count; index++)
        {
            var option = options[index]?.Trim() ?? string.Empty;
            if (option.Length == 0)
            {
                return FailQuestion($"Question {number}: option {index + 1} is required.");
            }

            if (option.Length > OptionMaxLength)
            {
                return FailQuestion($"Question {number}: option {index + 1} must be at most {OptionMaxLength} characters.");
            }

            trimmed.Add(option);
        }

        if (trimmed.Distinct(StringComparer.OrdinalIgnoreCase).Count() != trimmed.Count)
        {
            return FailQuestion($"Question {number}: the options must all be different.");
        }

        // One index into the options: exactly one option can be correct, and it must exist.
        if (question.CorrectOptionIndex < 0 || question.CorrectOptionIndex >= trimmed.Count)
        {
            return FailQuestion($"Question {number}: choose exactly one correct option.");
        }

        return Result.Success(new HsQuizQuestion(text, trimmed, question.CorrectOptionIndex));
    }

    private static Result<HsQuiz> Fail(string message) => Result.Failure<HsQuiz>(Invalid(message));

    private static Result<HsQuizQuestion> FailQuestion(string message) => Result.Failure<HsQuizQuestion>(Invalid(message));

    private static Error Invalid(string message) => new(ErrorKind.Validation, "quiz_invalid", message, "quiz");
}
