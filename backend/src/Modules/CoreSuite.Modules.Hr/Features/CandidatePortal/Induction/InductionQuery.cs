using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;

internal static class InductionErrors
{
    public static readonly Error AnswersInvalid = new(
        ErrorKind.Validation, "quiz_answers_invalid", "Give exactly one answer per question, each one of that question's options.", "answers");

    public static readonly Error NoQuiz = new(
        ErrorKind.Validation, "quiz_not_available", "This document has no quiz. Confirm that you have read it instead.", "versionId");

    public static readonly Error HasQuiz = new(
        ErrorKind.Validation, "quiz_required", "This document has a quiz. Answer the quiz to complete it.", "versionId");
}

/// <summary>A locked version with what the induction shows of it.</summary>
internal sealed record LockedVersionRow(CandidateHsVersion Locked, HsDocumentVersion Version, string Title);

/// <summary>Reads a candidate's locked H&amp;S versions for the induction endpoints.</summary>
internal static class InductionQuery
{
    /// <summary>Every locked version in title order (the order the candidate sees and the acknowledgement lists).</summary>
    public static async Task<List<LockedVersionRow>> LoadLockedAsync(this HrDbContext db, Guid candidateId, bool track, CancellationToken ct)
    {
        // Two queries: AsNoTracking anywhere in a query makes all of it untracked, and a tracked locked row is what the
        // quiz and read handlers change.
        var lockedRows = track
            ? await db.CandidateHsVersions.Where(row => row.CandidateId == candidateId).ToListAsync(ct)
            : await db.CandidateHsVersions.AsNoTracking().Where(row => row.CandidateId == candidateId).ToListAsync(ct);
        var versionIds = lockedRows.Select(row => row.HsDocumentVersionId).ToList();
        var versions = await (from version in db.HsDocumentVersions.AsNoTracking()
                              where versionIds.Contains(version.Id)
                              join document in db.HsDocuments.AsNoTracking() on version.HsDocumentId equals document.Id
                              select new { Version = version, document.Title, DocumentId = document.Id }).ToDictionaryAsync(row => row.Version.Id, ct);
        return [.. lockedRows
            .Select(row => (Row: row, Info: versions[row.HsDocumentVersionId]))
            .OrderBy(pair => pair.Info.Title, StringComparer.OrdinalIgnoreCase).ThenBy(pair => pair.Info.DocumentId)
            .Select(pair => new LockedVersionRow(pair.Row, pair.Info.Version, pair.Info.Title))];
    }

    /// <summary>The one locked version of the request, or null when the candidate is not locked to it (AC-16.10).</summary>
    public static async Task<LockedVersionRow?> FindLockedAsync(this HrDbContext db, Guid candidateId, Guid versionId, bool track, CancellationToken ct) =>
        (await db.LoadLockedAsync(candidateId, track, ct)).SingleOrDefault(row => row.Version.Id == versionId);

    /// <summary>The item as the candidate sees it. The correct option index is never copied (AC-16.2).</summary>
    public static InductionItem ToItem(this LockedVersionRow row) => new(
        row.Version.Id,
        row.Title,
        row.Version.Version,
        row.Version.Quiz is not null,
        [.. (row.Version.Quiz?.Questions ?? []).Select(question => new InductionQuestion(question.Text, question.Options))],
        row.Locked.IsCompleted,
        row.Locked.CompletedAt,
        row.Locked.QuizAttempts);
}
