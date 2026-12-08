using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadHsAcknowledgement;

/// <summary>The candidate's own signed H&amp;S acknowledgement, found only through the token.</summary>
public sealed class DownloadHsAcknowledgementHandler(HrDbContext db, IFileStorageService storage)
{
    public async Task<Result<DocumentContent>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        if (PortalAccess.HsAcknowledgementDenial(candidate, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<DocumentContent>(denial);
        }

        // The document is the induction of the candidate the token resolved to, never an id from the request.
        var documentId = await db.HsInductions.AsNoTracking()
            .Where(induction => induction.CandidateId == candidate!.Id)
            .Select(induction => (Guid?)induction.DocumentId)
            .SingleOrDefaultAsync(ct);
        return documentId is null
            ? Result.Failure<DocumentContent>(PortalErrors.NoInduction)
            : await db.ReadDocumentAsync(storage, documentId.Value, ct);
    }
}
