using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
        // The right-to-work proof may also be a JPEG or PNG (a photo of a passport); everything else stays a PDF.
        When(request => request.DocumentTypeId == DocumentTypeIds.RightToWork, () => RuleFor(request => request.File).ProofFile())
            .Otherwise(() => RuleFor(request => request.File).PdfFile());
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
    private readonly CandidateDocumentStore _store = new(db, storage, logger);

    /// <summary>Stores the file as the candidate's document of the given type, replacing an earlier one of that type.</summary>
    /// <remarks>The request has passed <see cref="UploadCandidateDocumentValidator"/>: file and type are present and allowed.</remarks>
    public async Task<Result<DocumentResponse>> HandleAsync(string token, UploadCandidateDocumentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var documentTypeId = request.DocumentTypeId ?? throw new ArgumentException("The document type is required.", nameof(request));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.Denial(candidate, now) is { } denial)
        {
            return Result.Failure<DocumentResponse>(denial);
        }

        // Storing, replacing, auditing and the commit are the same for every uploader.
        return Result.Success(await _store.StoreAsync(
            transaction, candidate!, request.File, documentTypeId, AuditLog.CandidateActor, now, ct));
    }
}
