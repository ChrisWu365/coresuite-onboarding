using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Contracts.CreateContract;

/// <summary>The multipart form of a contract upload: the <c>title</c> field and the unsigned PDF in the <c>file</c> part.</summary>
public sealed class CreateContractRequest
{
    [FromForm(Name = "title")]
    public string? Title { get; init; }

    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}

public sealed class CreateContractValidator : AbstractValidator<CreateContractRequest>
{
    public CreateContractValidator()
    {
        RuleFor(request => request.Title)
            .Cascade(CascadeMode.Stop)
            .Must(title => !string.IsNullOrWhiteSpace(title)).WithMessage(Contract.TitleRequired.Message)
            .Must(title => title!.Trim().Length <= Contract.TitleMaxLength).WithMessage(Contract.TitleTooLong.Message);
        RuleFor(request => request.File).PdfFile();
    }
}

public sealed class CreateContractHandler(HrDbContext db, ICurrentUser currentUser, IFileStorageService storage)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <remarks>The request has passed <see cref="CreateContractValidator"/>: title and file are present and valid.</remarks>
    public async Task<Result<ContractResponse>> HandleAsync(Guid employeeId, CreateContractRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var file = request.File;
        var actor = currentUser.RequireUserId();

        // Employee locked like every other change to it, so a status change cannot slip in between the check and the insert.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<ContractResponse>(EmployeeErrors.NotFound);
        }

        if (!Contract.IsAllowedFor(employee.LifecycleStatus))
        {
            return Result.Failure<ContractResponse>(Contract.EmployeeNotEligible);
        }

        var type = await db.DocumentTypes.SingleAsync(row => row.Id == DocumentTypeIds.EmploymentContracts, ct);
        var now = DateTimeOffset.UtcNow;
        var saved = await _commit.StoreAndCommitAsync(transaction, file, async storageKey =>
        {
            var document = Document.ForEmployee(
                employee.Id, type.Id, PdfUploadRules.DisplayName(file), PdfUploadRules.ContentType, file.Length, storageKey);
            db.Documents.Add(document);
            var contract = Contract.Create(employee.Id, request.Title!, document.Id);
            db.Contracts.Add(contract);
            db.AddContractTransition(contract, ContractAuditActions.Created, null, actor, now);
            await db.SaveChangesAsync(ct);
            return (contract, document);
        }, ct);

        return Result.Success(ContractResponse.From(saved.contract, DocumentResponse.From(saved.document, type), null, now));
    }
}
