using System.Security.Cryptography;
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
            // caller that is the same as a document that does not exist.
            return Result.Failure<DocumentContent>(DocumentErrors.NotFound);
        }
        catch (CryptographicException exception)
        {
            // Tampering or a wrong key, not a missing document: a server error that is logged by its handler
            // and names the document for the operator, but gives the caller nothing.
            throw new StoredFileUnreadableException($"document {id}", exception);
        }
    }
}
