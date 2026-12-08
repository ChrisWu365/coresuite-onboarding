using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadInductionPdf;

/// <summary>The locked PDF of one of the candidate's H&amp;S versions.</summary>
public sealed class DownloadInductionPdfHandler(HrDbContext db, IFileStorageService storage)
{
    public async Task<Result<DocumentContent>> HandleAsync(string token, Guid versionId, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        if (PortalAccess.InductionDenial(candidate, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<DocumentContent>(denial);
        }

        // Only a version the candidate is locked to: the id in the URL alone never selects a document.
        var row = await db.FindLockedAsync(candidate!.Id, versionId, track: false, ct);
        return row is null
            ? Result.Failure<DocumentContent>(PortalErrors.VersionNotFound)
            : await db.ReadDocumentAsync(storage, row.Version.DocumentId, ct);
    }
}
