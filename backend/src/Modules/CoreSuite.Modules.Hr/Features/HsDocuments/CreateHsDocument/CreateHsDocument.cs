using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.CreateHsDocument;

/// <summary>The multipart form of a new H&amp;S document: the text fields and the PDF or Word document (.docx, converted to PDF) in the <c>file</c> part.</summary>
public sealed class CreateHsDocumentRequest
{
    [FromForm(Name = "title")]
    public string? Title { get; init; }

    [FromForm(Name = "description")]
    public string? Description { get; init; }

    [FromForm(Name = "isMandatory")]
    public bool? IsMandatory { get; init; }

    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }

    /// <summary>
    /// Optional quiz as a JSON array of 3 to 5 questions: <c>[{"text":"...","options":["..."],"correctOptionIndex":0}]</c>.
    /// Required for a mandatory document; the item shape is <c>HsQuizQuestionResponse</c>.
    /// </summary>
    [FromForm(Name = "quiz")]
    public string? Quiz { get; init; }
}

public sealed class CreateHsDocumentValidator : AbstractValidator<CreateHsDocumentRequest>
{
    public CreateHsDocumentValidator(OfficeParsing parsing)
    {
        RuleFor(request => request.Title)
            .Cascade(CascadeMode.Stop)
            .Must(title => !string.IsNullOrWhiteSpace(title)).WithMessage(HsDocument.TitleRequired.Message)
            .Must(title => title!.Trim().Length <= HsDocument.TitleMaxLength).WithMessage(HsDocument.TitleTooLong.Message);
        RuleFor(request => request.Description)
            .Must(description => description is null || description.Trim().Length <= HsDocument.DescriptionMaxLength)
            .WithMessage(HsDocument.DescriptionTooLong.Message);
        RuleFor(request => request.IsMandatory).NotNull().WithMessage("IsMandatory is required.");
        HsUploadFile.HsFile(RuleFor(request => request.File), parsing);
    }
}

public sealed class CreateHsDocumentHandler(HrDbContext db, ICurrentUser currentUser, IFileStorageService storage, IPdfConverter converter)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <remarks>The request has passed <see cref="CreateHsDocumentValidator"/>: title, flag and file are present and valid.</remarks>
    public async Task<Result<HsDocumentResponse>> HandleAsync(CreateHsDocumentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var file = request.File;
        var actor = currentUser.RequireUserId();
        var now = DateTimeOffset.UtcNow;

        // Everything that can refuse the request runs before the file is converted or stored: nothing is left behind.
        var parsed = HsQuizJson.Parse(request.Quiz);
        if (parsed.IsFailure)
        {
            return Result.Failure<HsDocumentResponse>(parsed.Error);
        }

        var quiz = parsed.Value;
        try
        {
            HsDocument.EnsureQuizFor(request.IsMandatory!.Value, quiz);
        }
        catch (DomainException exception)
        {
            return Result.Failure<HsDocumentResponse>(exception.Error);
        }

        // A Word file is converted before the transaction opens (AC-15.1, AC-15.4).
        var prepared = await HsUploadFile.PrepareAsync(file, converter, ct);
        if (prepared.IsFailure)
        {
            return Result.Failure<HsDocumentResponse>(prepared.Error);
        }

        await using var upload = prepared.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var type = await db.DocumentTypes.SingleAsync(row => row.Id == DocumentTypeIds.HsDocs, ct);
        var saved = await _commit.StoreAndCommitAsync(transaction, upload.Pdf, async storageKey =>
        {
            var pdf = Document.ForHsDocument(PdfUploadRules.DisplayName(upload.Pdf), PdfUploadRules.ContentType, upload.Pdf.Length, storageKey);
            db.Documents.Add(pdf);
            var (document, version) = HsDocument.Create(request.Title, request.Description, request.IsMandatory!.Value, pdf.Id, quiz, upload.Format, now);
            db.HsDocuments.Add(document);
            db.HsDocumentVersions.Add(version);
            db.AddHsDocumentAction(document.Id, HsDocumentAuditActions.Published, actor, now, version.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await db.SaveChangesAsync(ct);
            return (document, pdf);
        }, ct);

        return Result.Success(HsDocumentResponse.From(saved.document, DocumentResponse.From(saved.pdf, type), 0, 0));
    }
}
