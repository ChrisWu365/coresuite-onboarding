using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>
/// Stores an uploaded file as a candidate's document of one type, for the public upload and the admin upload
/// alike: one document per (candidate, type), a second upload replaces the first, every upload is audited, and
/// no file is left behind when the database refuses the change.
/// </summary>
internal sealed partial class CandidateDocumentStore(HrDbContext db, IFileStorageService storage, ILogger logger)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <summary>Stores the file, saves the row and its audit entry, and commits <paramref name="transaction"/>.</summary>
    /// <remarks>
    /// The caller has opened the transaction, loaded <paramref name="candidate"/> with the row lock and checked
    /// that this upload is allowed; the file has passed <see cref="PdfUploadRules"/> and the type id is a seeded one.
    /// </remarks>
    public async Task<DocumentResponse> StoreAsync(
        IDbContextTransaction transaction, Candidate candidate, IFormFile file, short documentTypeId, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var type = await db.DocumentTypes.SingleAsync(row => row.Id == documentTypeId, ct);
        // The validator has accepted the file, so its content type follows from its signature.
        var contentType = ProofUploadRules.ContentTypeOf(file);
        var (document, replacedStorageKey) = await _commit.StoreAndCommitAsync(
            transaction, file, storageKey => SaveAsync(candidate, type, file, contentType, storageKey, actor, now, ct), ct, contentType);

        if (replacedStorageKey is not null)
        {
            // Only after the commit: until then the old file is still the one the row points at.
            await DeleteReplacedFileAsync(document.Id, replacedStorageKey);
        }

        return DocumentResponse.From(document, type);
    }

    private async Task DeleteReplacedFileAsync(Guid documentId, string replacedStorageKey)
    {
        try
        {
            await storage.DeleteAsync(replacedStorageKey, CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The replacement is committed and the new file is in place, so the upload did succeed; failing the
            // request now would make the uploader do it again for nothing. What remains is an unreferenced
            // (encrypted) file, reported here for clean-up. Only the document id and the exception type are
            // logged: file names and I/O messages (which contain paths) stay out of the log.
            LogReplacedFileNotDeleted(documentId, exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The replaced file of document {DocumentId} could not be deleted from storage ({Failure}); it is no longer referenced.")]
    private partial void LogReplacedFileNotDeleted(Guid documentId, string failure);

    private async Task<(Document Document, string? ReplacedStorageKey)> SaveAsync(
        Candidate candidate, DocumentType type, IFormFile file, string contentType, string storageKey, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var fileName = PdfUploadRules.DisplayName(file);
        var document = await db.Documents.SingleOrDefaultAsync(row => row.CandidateId == candidate.Id && row.DocumentTypeId == type.Id, ct);
        string? replacedStorageKey = null;
        if (document is null)
        {
            document = new Document
            {
                DocumentTypeId = type.Id,
                CandidateId = candidate.Id,
                OriginalFileName = fileName,
                ContentType = contentType,
                SizeBytes = file.Length,
                StorageKey = storageKey,
            };
            db.Documents.Add(document);
        }
        else
        {
            replacedStorageKey = document.ReplaceContent(fileName, contentType, file.Length, storageKey);
        }

        var action = replacedStorageKey is null ? CandidateAuditActions.DocumentUploaded : CandidateAuditActions.DocumentReplaced;
        db.AddCandidateAction(candidate, action, actor, now, detail: type.Code);
        await db.SaveChangesAsync(ct);
        return (document, replacedStorageKey);
    }
}
