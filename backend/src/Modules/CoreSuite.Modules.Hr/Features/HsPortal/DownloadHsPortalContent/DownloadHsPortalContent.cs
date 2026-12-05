using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsPortal.DownloadHsPortalContent;

public sealed class DownloadHsPortalContentHandler(HrDbContext db, IFileStorageService storage)
{
    /// <summary>The PDF of the exact version the row is for, when the row is one of the link employee's visible rows.</summary>
    public async Task<Result<DocumentContent>> HandleAsync(string token, Guid acknowledgementId, CancellationToken ct)
    {
        var subject = await db.FindSubjectByTokenAsync(token, ct);
        if (HsPortalAccess.Denial(subject, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<DocumentContent>(denial);
        }

        var row = await db.VisibleRows(subject!.EmployeeId).Where(candidate => candidate.Ack.Id == acknowledgementId).SingleOrDefaultAsync(ct);
        if (row is null)
        {
            return Result.Failure<DocumentContent>(HsPortalErrors.ItemNotFound);
        }

        var documentId = await db.HsDocumentVersions.AsNoTracking()
            .Where(version => version.HsDocumentId == row.Document.Id && version.Version == row.Ack.DocumentVersion)
            .Select(version => version.DocumentId)
            .SingleAsync(ct);
        return await db.ReadDocumentAsync(storage, documentId, ct);
    }
}
