using System.Globalization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.PublishHsVersion;

/// <summary>The multipart form of a new version: the PDF or Word document (.docx, converted to PDF) in the <c>file</c> part.</summary>
public sealed class PublishHsVersionRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }

    /// <summary>
    /// Optional quiz as a JSON array of 3 to 5 questions: <c>[{"text":"...","options":["..."],"correctOptionIndex":0}]</c>.
    /// Required for a mandatory document; the item shape is <c>HsQuizQuestionResponse</c>.
    /// </summary>
    [FromForm(Name = "quiz")]
    public string? Quiz { get; init; }
}

public sealed class PublishHsVersionValidator : AbstractValidator<PublishHsVersionRequest>
{
    public PublishHsVersionValidator(OfficeParsing parsing) => HsUploadFile.HsFile(RuleFor(request => request.File), parsing);
}

public sealed class PublishHsVersionHandler(HrDbContext db, ICurrentUser currentUser, IFileStorageService storage, IPdfConverter converter)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <remarks>The request has passed <see cref="PublishHsVersionValidator"/>: the file is present and valid.</remarks>
    public async Task<Result<HsDocumentResponse>> HandleAsync(Guid id, PublishHsVersionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var file = request.File;
        var actor = currentUser.RequireUserId();

        var parsed = HsQuizJson.Parse(request.Quiz);
        if (parsed.IsFailure)
        {
            return Result.Failure<HsDocumentResponse>(parsed.Error);
        }

        var quiz = parsed.Value;

        // An unlocked look first, so a request the locked check below would refuse never costs the converter a conversion.
        // It can be stale; the locked re-check stays authoritative.
        if (await db.HsDocuments.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct) is not { } unlocked)
        {
            return Result.Failure<HsDocumentResponse>(HsDocumentErrors.NotFound);
        }

        try
        {
            unlocked.EnsureCanPublish(quiz);
        }
        catch (DomainException exception)
        {
            return Result.Failure<HsDocumentResponse>(exception.Error);
        }

        // A Word file is converted before the transaction opens, so the document row is not locked while the converter works.
        var prepared = await HsUploadFile.PrepareAsync(file, converter, ct);
        if (prepared.IsFailure)
        {
            return Result.Failure<HsDocumentResponse>(prepared.Error);
        }

        await using var upload = prepared.Value;

        // The document row is locked until commit: two publishes run in turn and get versions n + 1 and n + 2.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockHsDocumentByIdAsync(id, ct) is not { } document)
        {
            return Result.Failure<HsDocumentResponse>(HsDocumentErrors.NotFound);
        }

        try
        {
            // Checked before the PDF is stored, so a refused request leaves no file behind.
            document.EnsureCanPublish(quiz);
        }
        catch (DomainException exception)
        {
            return Result.Failure<HsDocumentResponse>(exception.Error);
        }

        var type = await db.DocumentTypes.SingleAsync(row => row.Id == DocumentTypeIds.HsDocs, ct);
        var now = DateTimeOffset.UtcNow;
        try
        {
            var pdf = await _commit.StoreAndCommitAsync(transaction, upload.Pdf, async storageKey =>
            {
                var stored = Document.ForHsDocument(PdfUploadRules.DisplayName(upload.Pdf), PdfUploadRules.ContentType, upload.Pdf.Length, storageKey);
                db.Documents.Add(stored);
                var version = document.PublishVersion(stored.Id, quiz, upload.Format, now);
                db.HsDocumentVersions.Add(version);
                db.AddHsDocumentAction(
                    document.Id, HsDocumentAuditActions.Published, actor, now, version.Version.ToString(CultureInfo.InvariantCulture));
                // Same transaction: everyone who held an older version gets the new one, or the publish fails as a whole.
                // The document row is already locked, so the order is document -> employees, as in an assign.
                await db.RetargetAsync(document, actor, now, ct);
                await db.SaveChangesAsync(ct);
                return stored;
            }, ct);
            var counts = (await db.CountCurrentVersionAsync([document], ct))[document.Id];
            return Result.Success(HsDocumentResponse.From(document, DocumentResponse.From(pdf, type), counts.Pending, counts.Acknowledged));
        }
        // The lock makes both unreachable for ordinary requests; the indexes guarantee it whatever else writes the tables.
        // The stored file was already removed by the commit helper.
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException inner && IsDuplicateVersion(inner))
        {
            return Result.Failure<HsDocumentResponse>(HsDocumentErrors.VersionConflict);
        }
        catch (PostgresException postgres) when (HsAcknowledgementConfiguration.IsDuplicateRow(postgres))
        {
            // The set-based retarget insert met a row for the new version.
            return Result.Failure<HsDocumentResponse>(HsDocumentErrors.VersionConflict);
        }
    }

    private static bool IsDuplicateVersion(PostgresException exception) => exception is
    {
        SqlState: PostgresErrorCodes.UniqueViolation,
        ConstraintName: HsDocumentVersionConfiguration.UniqueVersionIndex,
    };
}
