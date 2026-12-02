using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;

/// <summary>The multipart form of an upload: the <c>file</c> part and the <c>documentTypeId</c> field.</summary>
public sealed class UploadCandidateDocumentRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }

    [FromForm(Name = "documentTypeId")]
    public short? DocumentTypeId { get; init; }
}

public sealed class UploadCandidateDocumentValidator : AbstractValidator<UploadCandidateDocumentRequest>
{
    public UploadCandidateDocumentValidator()
    {
        RuleFor(request => request.File).PdfFile();
        RuleFor(request => request.DocumentTypeId)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Document type is required.")
            .Must(id => DocumentTypeIds.AllowedForCandidates.Contains(id!.Value))
            .WithMessage("This document type cannot be uploaded by a candidate.");
    }
}

public sealed class UploadCandidateDocumentHandler(
    HrDbContext db, IFileStorageService storage, ILogger<UploadCandidateDocumentHandler> logger)
{
    /// <summary>Stores the file as the candidate's document of the given type, replacing an earlier one of that type.</summary>
    /// <remarks>The request has passed <see cref="UploadCandidateDocumentValidator"/>: file and type are present and allowed.</remarks>
    public async Task<Result<DocumentResponse>> HandleAsync(string token, UploadCandidateDocumentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        ArgumentNullException.ThrowIfNull(request.DocumentTypeId);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.Denial(candidate, now) is { } denial)
        {
            return Result.Failure<DocumentResponse>(denial);
        }

        var type = await db.DocumentTypes.SingleAsync(row => row.Id == request.DocumentTypeId, ct);
        string storageKey;
        await using (var content = request.File.OpenReadStream())
        {
            storageKey = await storage.UploadAsync(content, request.File.FileName, PdfUploadRules.ContentType, ct);
        }

        Document document;
        string? replacedStorageKey;
        try
        {
            (document, replacedStorageKey) = await SaveAsync(candidate!, type, request.File, storageKey, now, ct);
        }
        catch
        {
            // Storage and the database are not one transaction: the save failed, nothing is committed and nobody
            // will ever know this key, so the file just stored is removed again. Not cancellable, or a cancelled
            // request would leak it.
            await storage.DeleteAsync(storageKey, CancellationToken.None);
            throw;
        }

        // Deliberately outside the clean-up above and not cancellable: a COMMIT that fails here may still have
        // reached the database (lost acknowledgement, dropped connection). Deleting the file then would leave a
        // committed row pointing at nothing; keeping it costs at worst one unreferenced file.
        await transaction.CommitAsync(CancellationToken.None);

        if (replacedStorageKey is not null)
        {
            // Only after the commit: until then the old file is still the one the row points at.
            await DeleteReplacedFileAsync(document.Id, replacedStorageKey);
        }

        return Result.Success(DocumentResponse.From(document, type));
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
            // request now would make the candidate upload again for nothing. What remains is an unreferenced
            // (encrypted) file, reported here for clean-up. Only the document id and the exception type are
            // logged: file names and I/O messages (which contain paths) stay out of the log.
            logger.LogWarning(
                "The replaced file of document {DocumentId} could not be deleted from storage ({Failure}); it is no longer referenced.",
                documentId,
                exception.GetType().Name);
        }
    }

    private async Task<(Document Document, string? ReplacedStorageKey)> SaveAsync(
        Candidate candidate, DocumentType type, IFormFile file, string storageKey, DateTimeOffset now, CancellationToken ct)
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
                ContentType = PdfUploadRules.ContentType,
                SizeBytes = file.Length,
                StorageKey = storageKey,
            };
            db.Documents.Add(document);
        }
        else
        {
            replacedStorageKey = document.ReplaceContent(fileName, PdfUploadRules.ContentType, file.Length, storageKey);
        }

        var action = replacedStorageKey is null ? CandidateAuditActions.DocumentUploaded : CandidateAuditActions.DocumentReplaced;
        db.AddCandidateAction(candidate, action, AuditLog.CandidateActor, now, detail: type.Code);
        await db.SaveChangesAsync(ct);
        return (document, replacedStorageKey);
    }
}
