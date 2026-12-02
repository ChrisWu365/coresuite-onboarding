using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;

/// <summary>The decrypted content of a document with what the browser needs to save it.</summary>
public sealed record DocumentContent(Stream Content, string ContentType, string FileName);

public sealed class DownloadDocumentHandler(HrDbContext db, IFileStorageService storage)
{
    public async Task<Result<DocumentContent>> HandleAsync(Guid id, CancellationToken ct)
    {
        var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (document is null)
        {
            return Result.Failure<DocumentContent>(DocumentErrors.NotFound);
        }

        try
        {
            var content = await storage.GetStreamAsync(document.StorageKey, ct);
            return Result.Success(new DocumentContent(content, document.ContentType, document.OriginalFileName));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            // The row exists but storage has no readable file for it (lost volume, restored database). For the
            // caller that is the same as a document that does not exist. A file that fails to decrypt is not
            // caught here: that is tampering or a wrong key and must surface as a server error.
            return Result.Failure<DocumentContent>(DocumentErrors.NotFound);
        }
    }
}
