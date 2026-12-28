using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Candidates.UploadDocument;

/// <summary>The multipart form of an admin upload: the <c>file</c> part and the <c>documentTypeId</c> field.</summary>
public sealed class AdminUploadDocumentRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }

    [FromForm(Name = "documentTypeId")]
    public short? DocumentTypeId { get; init; }
}

public sealed class AdminUploadDocumentValidator : AbstractValidator<AdminUploadDocumentRequest>
{
    public AdminUploadDocumentValidator()
    {
        When(request => request.DocumentTypeId == DocumentTypeIds.RightToWork, () => RuleFor(request => request.File).ProofFile())
            .Otherwise(() => RuleFor(request => request.File).PdfFile());
        // Unlike a candidate, an administrator may upload every type (contracts, health and safety documents, ...).
        RuleFor(request => request.DocumentTypeId)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Document type is required.")
            .Must(id => DocumentTypeIds.All.Contains(id!.Value)).WithMessage("Unknown document type.");
    }
}

public sealed class AdminUploadDocumentHandler(
    HrDbContext db, ICurrentUser currentUser, IFileStorageService storage, ILogger<AdminUploadDocumentHandler> logger)
{
    private readonly CandidateDocumentStore _store = new(db, storage, logger);

    /// <summary>Stores the file as the candidate's document of the given type, replacing an earlier one of that type.</summary>
    /// <remarks>The request has passed <see cref="AdminUploadDocumentValidator"/>: file and type are present and valid.</remarks>
    public async Task<Result<DocumentResponse>> HandleAsync(Guid id, AdminUploadDocumentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var documentTypeId = request.DocumentTypeId ?? throw new ArgumentException("The document type is required.", nameof(request));

        // Locked like the public upload: two uploads of one type, or an upload racing a review decision, run in turn.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByIdAsync(id, ct);
        if (candidate is null)
        {
            return Result.Failure<DocumentResponse>(CandidateErrors.NotFound);
        }

        candidate.EnsureAcceptsAdminDocuments();

        // The generated agreement is the contract's document: replacing its content would change a Sent contract.
        if (documentTypeId == DocumentTypeIds.EmploymentContracts && await db.Contracts.AnyAsync(contract => contract.CandidateId == id, ct))
        {
            return Result.Failure<DocumentResponse>(CandidateErrors.AgreementDocumentLocked);
        }

        // What a signature points to never changes, in any status (AC-49.9). Signing holds the candidate row too, so this cannot race it.
        if (await db.ContractSignatures.AnyAsync(
            signature => signature.CandidateId == id
                && db.Documents.Any(document => document.Id == signature.SignedDocumentId && document.DocumentTypeId == documentTypeId),
            ct))
        {
            return Result.Failure<DocumentResponse>(CandidateErrors.SignedDocumentLocked);
        }

        return Result.Success(await _store.StoreAsync(
            transaction, candidate, request.File, documentTypeId, currentUser.RequireUserId(), DateTimeOffset.UtcNow, ct));
    }
}
