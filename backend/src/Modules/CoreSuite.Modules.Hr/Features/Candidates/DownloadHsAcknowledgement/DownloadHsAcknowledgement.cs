using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.DownloadHsAcknowledgement;

/// <summary>The signed H&amp;S acknowledgement of a candidate, for administrators. Unknown candidate or not yet signed: 404.</summary>
public sealed class DownloadCandidateHsAcknowledgementHandler(HrDbContext db, IFileStorageService storage, ICurrentUser user)
{
    public async Task<Result<DocumentContent>> HandleAsync(Guid candidateId, CancellationToken ct)
    {
        var documentId = await db.HsInductions.AsNoTracking()
            .Where(induction => induction.CandidateId == candidateId)
            .Select(induction => (Guid?)induction.DocumentId)
            .SingleOrDefaultAsync(ct);
        if (documentId is null)
        {
            return Result.Failure<DocumentContent>(CandidateErrors.NotFound);
        }

        var content = await db.ReadDocumentAsync(storage, documentId.Value, ct);
        if (content.IsFailure)
        {
            return content;
        }

        // Logged after the content is read and before it is returned (AC-41.9); no entry, no file (AC-41.11).
        try
        {
            await db.AddFileViewAsync(user, DocumentTypeIds.HsAcknowledgements, candidateId, null, ct);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await content.Value.Content.DisposeAsync();
            throw;
        }

        return content;
    }
}
