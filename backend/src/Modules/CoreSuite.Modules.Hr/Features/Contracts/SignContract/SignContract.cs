using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Contracts.SignContract;

/// <summary>The multipart form of a signed upload: the signed PDF in the <c>file</c> part.</summary>
public sealed class SignContractRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}

public sealed class SignContractValidator : AbstractValidator<SignContractRequest>
{
    public SignContractValidator() => RuleFor(request => request.File).PdfFile();
}

public sealed class SignContractHandler(HrDbContext db, ICurrentUser currentUser, IFileStorageService storage)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <remarks>The request has passed <see cref="SignContractValidator"/>: the file is present and a valid PDF.</remarks>
    public async Task<Result<ContractResponse>> HandleAsync(Guid id, SignContractRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        var file = request.File;
        var actor = currentUser.RequireUserId();

        // The row lock is held across the file write on purpose: a concurrent cancel waits, then meets Signed (409),
        // so a signed PDF never lands on a cancelled contract. The cost is a request that waits for one upload.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockContractByIdAsync(id, ct) is not { } contract)
        {
            return Result.Failure<ContractResponse>(ContractErrors.NotFound);
        }

        var now = DateTimeOffset.UtcNow;
        if (await db.ExpireIfLapsedAsync(contract, transaction, actor, now, ct))
        {
            return Result.Failure<ContractResponse>(ContractErrors.Expired);
        }

        // Before anything is stored: a refused upload must leave no document row and no file.
        try
        {
            contract.EnsureCanSign();
        }
        catch (DomainException exception)
        {
            return Result.Failure<ContractResponse>(exception.Error);
        }

        var type = await db.DocumentTypes.SingleAsync(row => row.Id == DocumentTypeIds.SignedContracts, ct);
        await _commit.StoreAndCommitAsync(transaction, file, async storageKey =>
        {
            var document = Document.ForEmployee(
                contract.EmployeeId!.Value, type.Id, PdfUploadRules.DisplayName(file), PdfUploadRules.ContentType, file.Length, storageKey);
            db.Documents.Add(document);
            var from = contract.Status;
            contract.Sign(document.Id, now);
            db.AddContractTransition(contract, ContractAuditActions.ContractSigned, from, actor, now);
            await db.SaveChangesAsync(ct);
            return document.Id;
        }, ct);

        return Result.Success(await db.ToResponseAsync(contract, now, ct));
    }
}
