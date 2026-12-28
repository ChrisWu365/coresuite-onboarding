using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

internal static class CandidateDetailQuery
{
    /// <summary>
    /// The candidate with its full history, oldest entry first, and the metadata of its documents. Shared by the
    /// detail endpoint and the review decisions, which answer with the same read-back. <paramref name="access"/> is required so no
    /// caller can build a detail without deciding what the member may read.
    /// </summary>
    public static async Task<Result<CandidateDetail>> LoadCandidateDetailAsync(
        this HrDbContext db, Guid id, DetailAccess access, CancellationToken ct)
    {
        var found = await db.Candidates.AsNoTracking()
            .Where(row => row.Id == id)
            .Select(row => new { Candidate = row, Fingerprint = EF.Property<string?>(row, PersonEmails.IndexColumn) })
            .SingleOrDefaultAsync(ct);
        if (found is null)
        {
            return Result.Failure<CandidateDetail>(CandidateErrors.NotFound);
        }

        var candidate = found.Candidate;

        var history = await db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.CandidateEntity && log.EntityId == id)
            .OrderBy(log => log.OccurredAt)
            .ThenBy(log => log.Id)
            .ToListAsync(ct);

        return Result.Success(CandidateDetail.From(
            candidate, history, await db.ListCandidateDocumentsAsync(id, ct), await db.LoadAgreementInfoAsync(candidate, ct),
            await db.LoadPreviousEmploymentAsync(candidate, found.Fingerprint, ct),
            await db.HasEnteredDetailsAsync(candidate, ct), access));
    }

    /// <summary>
    /// The ended employment of the same person. Before activation it is the record an activation would continue
    /// (<see cref="PersonEmails.FormerEmployeeIdAsync"/>, matched by the email fingerprint, nothing decrypted); after it, the
    /// record the new employee continues, which is no longer "not yet rehired". Only the one linked row is read.
    /// </summary>
    private static async Task<PreviousEmploymentInfo?> LoadPreviousEmploymentAsync(this HrDbContext db, Candidate candidate, string? fingerprint, CancellationToken ct)
    {
        Guid? formerId;
        if (candidate.ConvertedEmployeeId is { } employeeId)
        {
            formerId = await db.Employees.AsNoTracking().Where(row => row.Id == employeeId).Select(row => row.PreviousEmployeeId).SingleOrDefaultAsync(ct);
        }
        else
        {
            formerId = fingerprint is null ? null : await db.FormerEmployeeIdAsync(fingerprint, ct);
        }

        return formerId is null
            ? null
            : await db.Employees.AsNoTracking()
                .Where(row => row.Id == formerId)
                .Select(row => new PreviousEmploymentInfo(row.Id, row.FullName, row.EndDate))
                .SingleOrDefaultAsync(ct);
    }
}
