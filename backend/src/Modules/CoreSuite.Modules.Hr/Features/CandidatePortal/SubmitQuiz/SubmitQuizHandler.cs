using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitQuiz;

/// <summary>Scores a quiz answer on the server and records the attempt (AC-16.3, AC-16.5).</summary>
public sealed class SubmitQuizHandler(HrDbContext db)
{
    public async Task<Result<QuizResultResponse>> HandleAsync(string token, Guid versionId, SubmitQuizRequest request, CancellationToken ct)
    {
        // The candidate row lock serialises attempts, so two parallel answers count as two attempts and one pass is audited once.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.InductionDenial(candidate, now) is { } denial)
        {
            return Result.Failure<QuizResultResponse>(denial);
        }

        var row = await db.FindLockedAsync(candidate!.Id, versionId, track: true, ct);
        if (row is null)
        {
            return Result.Failure<QuizResultResponse>(PortalErrors.VersionNotFound);
        }

        if (row.Version.Quiz is not { } quiz)
        {
            return Result.Failure<QuizResultResponse>(InductionErrors.NoQuiz);
        }

        var attempts = row.Locked.QuizAttempts;
        // Completed is final: a later answer reads as completed and changes nothing, not even the attempt count.
        if (row.Locked.IsCompleted)
        {
            return Result.Success(new QuizResultResponse(true, quiz.Questions.Count, quiz.Questions.Count, [], attempts));
        }

        var scored = QuizScoring.Score(quiz, request.Answers);
        if (scored.IsFailure)
        {
            return Result.Failure<QuizResultResponse>(scored.Error);
        }

        row.Locked.RecordQuizAttempt(scored.Value.Passed, now);
        if (scored.Value.Passed)
        {
            db.AddCandidateAction(
                candidate, CandidateAuditActions.HsQuizPassed, AuditLog.CandidateActor, now, $"{row.Version.HsDocumentId} v{row.Version.Version}");
        }

        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new QuizResultResponse(
            scored.Value.Passed, scored.Value.CorrectCount, scored.Value.QuestionCount, scored.Value.WrongQuestionNumbers, row.Locked.QuizAttempts));
    }
}
