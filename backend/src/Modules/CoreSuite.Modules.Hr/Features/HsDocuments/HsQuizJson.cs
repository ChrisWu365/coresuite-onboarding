using System.Text.Json;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.HsDocuments;

/// <summary>Reads the <c>quiz</c> form field (a JSON array of questions) into a checked <see cref="HsQuiz"/>.</summary>
internal static class HsQuizJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    // Every member is optional on the wire: a missing one becomes an empty value that the quiz rules then refuse with
    // the question number, instead of a bare "malformed JSON".
    private sealed record QuestionInput(string? Text, List<string?>? Options, int? CorrectOptionIndex);

    /// <summary>A blank field means no quiz (null); malformed JSON or a broken rule is a 400 on <c>quiz</c>.</summary>
    public static Result<HsQuiz?> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Result.Success<HsQuiz?>(null);
        }

        List<QuestionInput?>? input;
        try
        {
            input = JsonSerializer.Deserialize<List<QuestionInput?>>(json, Options);
        }
        catch (JsonException)
        {
            return Result.Failure<HsQuiz?>(HsDocumentErrors.QuizMalformed);
        }

        if (input is null)
        {
            return Result.Failure<HsQuiz?>(HsDocumentErrors.QuizMalformed);
        }

        var questions = input.Select(question => new HsQuizQuestion(
            question?.Text ?? string.Empty, question?.Options?.Select(option => option ?? string.Empty).ToList() ?? [], question?.CorrectOptionIndex ?? -1)).ToList();
        var quiz = HsQuiz.Create(questions);
        return quiz.IsSuccess ? Result.Success<HsQuiz?>(quiz.Value) : Result.Failure<HsQuiz?>(quiz.Error);
    }
}
