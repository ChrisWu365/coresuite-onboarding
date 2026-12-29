using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates.PublishContractTemplateVersion;

/// <summary>The multipart form of a new version: the <c>.docx</c> in the <c>file</c> part.</summary>
public sealed class PublishContractTemplateVersionRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}

public sealed class PublishContractTemplateVersionValidator : AbstractValidator<PublishContractTemplateVersionRequest>
{
    public PublishContractTemplateVersionValidator(OfficeParsing parsing) =>
        RuleFor(request => request.File).DocxFile(parsing, rejectSample: true);
}

public sealed class PublishContractTemplateVersionHandler(
    HrDbContext db, ICurrentUser currentUser, IFileStorageService storage, OfficeParsing parsing)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <remarks>The request has passed <see cref="PublishContractTemplateVersionValidator"/>: the file is present and valid.</remarks>
    public async Task<Result<ContractTemplateResponse>> HandleAsync(
        Guid id, PublishContractTemplateVersionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var file = request.File;
        var actor = currentUser.RequireUserId();
        // The version shows who published it, by address; the audit row keeps the stable user id.
        var publisher = currentUser.RequireEmail();

        // Parsed before the lock, so a wait for a parsing slot holds no row. It is answered below, after the template's own checks.
        var fileError = await ContractTemplateFiles.InspectAsync(parsing, file, ct);

        // The template row is locked until commit: two publishes run in turn and get versions n + 1 and n + 2.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockContractTemplateByIdAsync(id, ct) is not { } template)
        {
            return Result.Failure<ContractTemplateResponse>(ContractTemplateErrors.NotFound);
        }

        // Everything that can refuse the request runs before the file is stored, so a refusal leaves nothing behind.
        try
        {
            template.EnsureCanPublish();
        }
        catch (DomainException exception)
        {
            return Result.Failure<ContractTemplateResponse>(exception.Error);
        }

        if (fileError is not null)
        {
            return Result.Failure<ContractTemplateResponse>(fileError);
        }

        var now = DateTimeOffset.UtcNow;
        try
        {
            return Result.Success(await _commit.StoreAndCommitAsync(transaction, file, async storageKey =>
            {
                var docx = Document.ForContractTemplate(PdfUploadRules.DisplayName(file), DocxUploadRules.ContentType, file.Length, storageKey);
                db.Documents.Add(docx);
                var version = template.PublishVersion(docx.Id, publisher, now);
                db.ContractTemplateVersions.Add(version);
                db.AddContractTemplateAction(
                    template.Id, ContractTemplateAuditActions.VersionPublished, actor, now,
                    version.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
                await db.SaveChangesAsync(ct);
                return ContractTemplateResponse.From(template, version.PublishedAt);
            }, ct, DocxUploadRules.ContentType));
        }
        // The lock makes this unreachable for ordinary requests; the index guarantees it whatever else writes the table.
        // The stored file was already removed by the commit helper.
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ContractTemplateVersionConfiguration.UniqueVersionIndex,
        })
        {
            return Result.Failure<ContractTemplateResponse>(ContractTemplateErrors.VersionConflict);
        }
    }
}
