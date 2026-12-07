using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadAgreement;

/// <summary>The unsigned draft of the agreement: the one document a candidate can download, found only through the token.</summary>
public sealed class DownloadAgreementHandler(HrDbContext db, IFileStorageService storage)
{
    public async Task<Result<DocumentContent>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        if (PortalAccess.AgreementDenial(candidate, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<DocumentContent>(denial);
        }

        // The document is the agreement of the candidate the token resolved to, never an id from the request.
        var agreement = await db.LoadAgreementAsync(candidate!.Id, ct);
        return agreement is null
            ? Result.Failure<DocumentContent>(PortalErrors.NoAgreement)
            : await db.ReadDocumentAsync(storage, agreement.Document.Id, ct);
    }
}
