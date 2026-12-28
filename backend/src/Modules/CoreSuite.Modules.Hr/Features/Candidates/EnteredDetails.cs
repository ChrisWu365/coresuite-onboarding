using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

internal static class EnteredDetails
{
    /// <summary>
    /// The one definition of "the candidate has entered something": a saved wizard step, an uploaded document or a submission.
    /// The detail reports it and the correction refuses a new link by it (AC-46.18). Form fields alone do not say it: the invite
    /// can set the mobile phone.
    /// </summary>
    public static async Task<bool> HasEnteredDetailsAsync(this HrDbContext db, Candidate candidate, CancellationToken ct) =>
        candidate.SubmittedAt is not null
        || await db.Documents.AnyAsync(document => document.CandidateId == candidate.Id, ct)
        || await db.AuditLogs.AnyAsync(
            log => log.EntityType == AuditLog.CandidateEntity && log.EntityId == candidate.Id && log.Action == CandidateAuditActions.StepSaved, ct);
}
