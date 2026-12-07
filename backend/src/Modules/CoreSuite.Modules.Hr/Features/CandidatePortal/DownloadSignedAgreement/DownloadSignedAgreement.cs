using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadSignedAgreement;

/// <summary>The sealed copy of the candidate's own signed agreement, found only through the token.</summary>
public sealed class DownloadSignedAgreementHandler(HrDbContext db, IFileStorageService storage)
{
    public async Task<Result<DocumentContent>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        if (PortalAccess.SignedAgreementDenial(candidate, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<DocumentContent>(denial);
        }

        // The document is the signature of the candidate the token resolved to, never an id from the request.
        var documentId = await db.ContractSignatures.AsNoTracking()
            .Where(signature => signature.CandidateId == candidate!.Id)
            .Select(signature => (Guid?)signature.SignedDocumentId)
            .SingleOrDefaultAsync(ct);
        return documentId is null
            ? Result.Failure<DocumentContent>(PortalErrors.NoAgreement)
            : await db.ReadDocumentAsync(storage, documentId.Value, ct);
    }
}
