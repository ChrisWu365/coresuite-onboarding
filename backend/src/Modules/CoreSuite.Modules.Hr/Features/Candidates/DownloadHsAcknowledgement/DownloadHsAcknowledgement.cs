using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.DownloadHsAcknowledgement;

/// <summary>The signed H&amp;S acknowledgement of a candidate, for administrators. Unknown candidate or not yet signed: 404.</summary>
public sealed class DownloadCandidateHsAcknowledgementHandler(HrDbContext db, IFileStorageService storage)
{
    public async Task<Result<DocumentContent>> HandleAsync(Guid candidateId, CancellationToken ct)
    {
        var documentId = await db.HsInductions.AsNoTracking()
            .Where(induction => induction.CandidateId == candidateId)
            .Select(induction => (Guid?)induction.DocumentId)
            .SingleOrDefaultAsync(ct);
        return documentId is null
            ? Result.Failure<DocumentContent>(CandidateErrors.NotFound)
            : await db.ReadDocumentAsync(storage, documentId.Value, ct);
    }
}
