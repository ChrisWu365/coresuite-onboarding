using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;

/// <summary>The server's score of one quiz answer: how many were right and which questions (from 1) were wrong.</summary>
internal sealed record QuizScore(int CorrectCount, int QuestionCount, IReadOnlyList<int> WrongQuestionNumbers)
{
    /// <summary>100 % is the pass mark (AC-16.3): one wrong answer fails.</summary>
    public bool Passed => WrongQuestionNumbers.Count == 0;
}

/// <summary>Scores on the server so the correct options never reach the portal.</summary>
internal static class QuizScoring
{
    public static Result<QuizScore> Score(HsQuiz quiz, IReadOnlyList<int> answers)
    {
        var questions = quiz.Questions;
        if (answers.Count != questions.Count)
        {
            return Result.Failure<QuizScore>(InductionErrors.AnswersInvalid);
        }

        var wrong = new List<int>();
        for (var index = 0; index < questions.Count; index++)
        {
            if (answers[index] < 0 || answers[index] >= questions[index].Options.Count)
            {
                return Result.Failure<QuizScore>(InductionErrors.AnswersInvalid);
            }

            if (answers[index] != questions[index].CorrectOptionIndex)
            {
                wrong.Add(index + 1);
            }
        }

        return Result.Success(new QuizScore(questions.Count - wrong.Count, questions.Count, wrong));
    }
}
