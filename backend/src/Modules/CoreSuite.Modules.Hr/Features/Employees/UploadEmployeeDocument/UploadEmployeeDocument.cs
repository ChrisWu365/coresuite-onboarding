using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.UploadEmployeeDocument;

/// <summary>The multipart form of an employee upload: the <c>file</c> part and the <c>documentTypeId</c> field.</summary>
public sealed class UploadEmployeeDocumentRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }

    [FromForm(Name = "documentTypeId")]
    public short? DocumentTypeId { get; init; }
}

public sealed class UploadEmployeeDocumentValidator : AbstractValidator<UploadEmployeeDocumentRequest>
{
    public UploadEmployeeDocumentValidator()
    {
        RuleFor(request => request.File).PdfFile();
        RuleFor(request => request.DocumentTypeId)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Document type is required.")
            .Must(id => DocumentTypeIds.All.Contains(id!.Value)).WithMessage("Unknown document type.")
            .Must(id => DocumentTypeIds.AllowedForEmployees.Contains(id!.Value)).WithMessage("This document type cannot be uploaded for an employee.");
    }
}

public sealed class UploadEmployeeDocumentHandler(HrDbContext db, ICurrentUser currentUser, IFileStorageService storage)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <summary>Stores the file as a new document of the employee; an employee may have many documents of one type.</summary>
    /// <remarks>The request has passed <see cref="UploadEmployeeDocumentValidator"/>: file and type are present and valid.</remarks>
    public async Task<Result<DocumentResponse>> HandleAsync(Guid id, UploadEmployeeDocumentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var documentTypeId = request.DocumentTypeId ?? throw new ArgumentException("The document type is required.", nameof(request));
        var file = request.File;

        // Locked like a profile update, so the two run in turn.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var employee = await db.LockEmployeeByIdAsync(id, ct);
        if (employee is null)
        {
            return Result.Failure<DocumentResponse>(EmployeeErrors.NotFound);
        }

        var type = await db.DocumentTypes.SingleAsync(row => row.Id == documentTypeId, ct);
        var actor = currentUser.RequireUserId();
        var now = DateTimeOffset.UtcNow;
        var document = await _commit.StoreAndCommitAsync(transaction, file, async storageKey =>
        {
            var created = Document.ForEmployee(
                employee.Id, type.Id, PdfUploadRules.DisplayName(file), PdfUploadRules.ContentType, file.Length, storageKey);
            db.Documents.Add(created);
            db.AddEmployeeAction(employee, EmployeeAuditActions.DocumentUploaded, actor, now, detail: type.Code);
            await db.SaveChangesAsync(ct);
            return created;
        }, ct);

        return Result.Success(DocumentResponse.From(document, type));
    }
}
