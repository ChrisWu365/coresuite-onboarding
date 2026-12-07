using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Contracts;

/// <summary>An employment contract with its two PDFs (download through the document content endpoint).</summary>
/// <param name="Id">The contract id.</param>
/// <param name="EmployeeId">The employee the contract is for.</param>
/// <param name="Title">Free-text title, 1-200 characters.</param>
/// <param name="Status">The effective status: a sent contract past its sign-by date reads as <c>Expired</c>.</param>
/// <param name="UnsignedDocument">The PDF that is sent to the employee.</param>
/// <param name="SignedDocument">The signed PDF; empty until the contract is signed.</param>
/// <param name="ExpiresOn">The last day the employee may sign (New Zealand date); empty when the contract never expires.</param>
/// <param name="SentAt">When the contract was emailed (UTC); empty until then.</param>
/// <param name="SignedAt">When the signed PDF was recorded (UTC); empty until then.</param>
/// <param name="CreatedAt">When the contract was created (UTC).</param>
public sealed record ContractResponse(
    Guid Id,
    Guid EmployeeId,
    string Title,
    ContractStatus Status,
    DocumentResponse UnsignedDocument,
    DocumentResponse? SignedDocument,
    DateTimeOffset? SentAt,
    DateTimeOffset? SignedAt,
    DateOnly? ExpiresOn,
    DateTimeOffset CreatedAt)
{
    internal static ContractResponse From(Contract contract, DocumentResponse unsigned, DocumentResponse? signed, DateTimeOffset now) => new(
        contract.Id,
        contract.EmployeeId ?? throw new InvalidOperationException("The contract belongs to a candidate, not to an employee."),
        contract.Title,
        contract.EffectiveStatus(WorkCalendar.Today(now)),
        unsigned,
        signed,
        contract.SentAt,
        contract.SignedAt,
        contract.ExpiresOn,
        contract.CreatedAt);
}

internal static class ContractErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "contract_not_found", "Contract not found.");

    public static readonly Error Expired = new(
        ErrorKind.Conflict, "contract_expired", "The sign-by date has passed; the contract is now Expired.");

    public static readonly Error EmailFailed = new(
        ErrorKind.BadGateway, "contract_email_failed", "The email could not be sent, so the contract was not changed. Try again later.");
}

internal static class ContractQueries
{
    /// <summary>The contracts of one employee, newest first.</summary>
    public static async Task<IReadOnlyList<ContractResponse>> ListContractsAsync(
        this HrDbContext db, Guid employeeId, DateTimeOffset now, CancellationToken ct)
    {
        var contracts = await db.Contracts.AsNoTracking()
            .Where(contract => contract.EmployeeId == employeeId)
            .OrderByDescending(contract => contract.CreatedAt).ThenByDescending(contract => contract.Id)
            .ToListAsync(ct);
        return await db.ToResponsesAsync(contracts, now, ct);
    }

    public static async Task<ContractResponse> ToResponseAsync(this HrDbContext db, Contract contract, DateTimeOffset now, CancellationToken ct) =>
        (await db.ToResponsesAsync([contract], now, ct)).Single();

    private static async Task<IReadOnlyList<ContractResponse>> ToResponsesAsync(
        this HrDbContext db, IReadOnlyList<Contract> contracts, DateTimeOffset now, CancellationToken ct)
    {
        var documentIds = contracts.Select(contract => contract.UnsignedDocumentId)
            .Concat(contracts.Where(contract => contract.SignedDocumentId is not null).Select(contract => contract.SignedDocumentId!.Value))
            .ToList();
        var documents = await db.Documents.AsNoTracking().Include(document => document.DocumentType)
            .Where(document => documentIds.Contains(document.Id))
            .ToDictionaryAsync(document => document.Id, document => DocumentResponse.From(document, document.DocumentType!), ct);
        return contracts.Select(contract => ContractResponse.From(
            contract,
            documents[contract.UnsignedDocumentId],
            contract.SignedDocumentId is { } signedId ? documents[signedId] : null,
            now)).ToList();
    }
}
