using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates.CreateContractTemplate;

/// <summary>The multipart form of a new contract template: the title and the <c>.docx</c> in the <c>file</c> part.</summary>
public sealed class CreateContractTemplateRequest
{
    [FromForm(Name = "title")]
    public string? Title { get; init; }

    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}

public sealed class CreateContractTemplateValidator : AbstractValidator<CreateContractTemplateRequest>
{
    public CreateContractTemplateValidator(OfficeParsing parsing)
    {
        RuleFor(request => request.Title)
            .Cascade(CascadeMode.Stop)
            .Must(title => !string.IsNullOrWhiteSpace(title)).WithMessage(ContractTemplate.TitleRequired.Message)
            .Must(title => title!.Trim().Length <= ContractTemplate.TitleMaxLength).WithMessage(ContractTemplate.TitleTooLong.Message);
        RuleFor(request => request.File).DocxFile(parsing, rejectSample: true);
    }
}

public sealed class CreateContractTemplateHandler(
    HrDbContext db, ICurrentUser currentUser, IFileStorageService storage, OfficeParsing parsing)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <remarks>The request has passed <see cref="CreateContractTemplateValidator"/>: title and file are present and valid.</remarks>
    public async Task<Result<ContractTemplateResponse>> HandleAsync(CreateContractTemplateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var file = request.File;
        var actor = currentUser.RequireUserId();
        // The version shows who published it, by address; the audit row keeps the stable user id.
        var publisher = currentUser.RequireEmail();

        // Everything that can refuse the request runs before the file is stored, so a refusal leaves nothing behind.
        if (await ContractTemplateFiles.InspectAsync(parsing, file, ct) is { } fileError)
        {
            return Result.Failure<ContractTemplateResponse>(fileError);
        }

        // The usual duplicate is answered here without making PostgreSQL raise (and log) an error. lower(title) is
        // exactly the expression of the unique index, so the check and the index agree on what "same title" means.
        var title = request.Title!.Trim();
        if (await db.ContractTemplates.FromSql($"SELECT * FROM hr.contract_templates WHERE tenant_id = {db.RequiredTenantId()} AND lower(title) = lower({title})").AnyAsync(ct))
        {
            return Result.Failure<ContractTemplateResponse>(ContractTemplateErrors.DuplicateTitle);
        }

        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            return Result.Success(await _commit.StoreAndCommitAsync(transaction, file, async storageKey =>
            {
                var docx = Document.ForContractTemplate(PdfUploadRules.DisplayName(file), DocxUploadRules.ContentType, file.Length, storageKey);
                db.Documents.Add(docx);
                var (template, version) = ContractTemplate.Create(title, docx.Id, publisher, now);
                db.ContractTemplates.Add(template);
                db.ContractTemplateVersions.Add(version);
                db.AddContractTemplateAction(template.Id, ContractTemplateAuditActions.Created, actor, now, "1");
                await db.SaveChangesAsync(ct);
                return ContractTemplateResponse.From(template, version.PublishedAt);
            }, ct, DocxUploadRules.ContentType));
        }
        // Two requests passed the check above at the same moment; the unique index let only one through.
        // The stored file was already removed by the commit helper.
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ContractTemplateConfiguration.UniqueTitleIndex,
        })
        {
            return Result.Failure<ContractTemplateResponse>(ContractTemplateErrors.DuplicateTitle);
        }
    }
}
