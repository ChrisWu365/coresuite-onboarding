using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Storage;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>
/// The part every document upload shares: store the file, let the caller save its rows, and commit, without
/// leaving a file behind when the database refuses the change. Storage and the database are not one transaction,
/// so the order and the clean-up here are what keep them consistent.
/// </summary>
internal sealed class DocumentFileCommit(IFileStorageService storage)
{
    /// <summary>
    /// Stores <paramref name="file"/>, runs <paramref name="saveAsync"/> with the new storage key (it saves the rows
    /// that point at the file), then commits <paramref name="transaction"/>, which the caller has opened.
    /// </summary>
    public async Task<T> StoreAndCommitAsync<T>(
        IDbContextTransaction transaction, IFormFile file, Func<string, Task<T>> saveAsync, CancellationToken ct,
        string contentType = PdfUploadRules.ContentType)
    {
        string storageKey;
        await using (var content = file.OpenReadStream())
        {
            storageKey = await storage.UploadAsync(content, file.FileName, contentType, ct);
        }

        T saved;
        try
        {
            saved = await saveAsync(storageKey);
        }
        catch
        {
            // The save failed, nothing is committed and nobody will ever know this key, so the file just stored is
            // removed again. Not cancellable, or a cancelled request would leak it.
            await storage.DeleteAsync(storageKey, CancellationToken.None);
            throw;
        }

        // Deliberately outside the clean-up above and not cancellable: a COMMIT that fails here may still have
        // reached the database (lost acknowledgement, dropped connection). Deleting the file then would leave a
        // committed row pointing at nothing; keeping it costs at worst one unreferenced file.
        await transaction.CommitAsync(CancellationToken.None);
        return saved;
    }
}
