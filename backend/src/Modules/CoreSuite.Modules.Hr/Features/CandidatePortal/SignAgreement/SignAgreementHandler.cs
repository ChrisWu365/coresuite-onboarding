using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>
/// Signs the candidate's agreement: seals the unsigned PDF in memory, stores it, writes the signature row, signs the
/// contract and moves the candidate to <c>ContractSigned</c>, all in one transaction under the candidate's row lock; the
/// confirmation email follows the commit.
/// </summary>
/// <remarks>
/// Sealing runs before any file or row is written, so a failure (an unreadable PDF) throws out of the request and the
/// uncommitted transaction rolls back: nothing is left and signing again works (AC-14.7). The lock makes a second
/// concurrent request wait, then meet <c>ContractSigned</c> and be refused (AC-14.6).
/// </remarks>
public sealed partial class SignAgreementHandler(
    HrDbContext db, IFileStorageService storage, IEmailSender emailSender, TenantMail tenantMail, ILogger<SignAgreementHandler> logger)
{
    private readonly DocumentFileCommit _commit = new(storage);

    public async Task<Result<SignAgreementResponse>> HandleAsync(
        string token, SignAgreementRequest request, string ipAddress, string userAgent, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.AgreementDenial(candidate, now) is { } denial)
        {
            return Result.Failure<SignAgreementResponse>(denial);
        }

        // One normalised value for the certificate and the row, so the two never disagree.
        ipAddress = string.IsNullOrWhiteSpace(ipAddress) ? SigningClient.UnknownAddress : ipAddress.Trim();
        userAgent = userAgent.Length > ContractSignature.UserAgentMaxLength ? userAgent[..ContractSignature.UserAgentMaxLength] : userAgent;
        var accepted = SignatureRules.Validate(request, candidate!.LegalFullName);
        if (accepted.IsFailure)
        {
            return Result.Failure<SignAgreementResponse>(accepted.Error);
        }

        // A plain read, no contract lock: the agreement is changed only by requests that hold this candidate's row lock first
        // (generating it, signing it here, converting the candidate), and the employee routes reach only contracts that
        // already have an employee (ContractLocks). The candidate lock taken above therefore already serialises every writer.
        var contract = await db.Contracts.SingleOrDefaultAsync(row => row.CandidateId == candidate.Id && row.EmployeeId == null, ct);
        if (contract is null)
        {
            return Result.Failure<SignAgreementResponse>(PortalErrors.NoAgreement);
        }

        try
        {
            contract.EnsureCanSign();
        }
        catch (DomainException exception)
        {
            return Result.Failure<SignAgreementResponse>(exception.Error);
        }

        var unsigned = await ReadUnsignedAsync(contract.UnsignedDocumentId, ct);
        var unsignedHash = Convert.ToHexStringLower(SHA256.HashData(unsigned));
        var details = new SealDetails(
            contract.Id, contract.Title, candidate.LegalFullName, candidate.Email, now, ipAddress, userAgent,
            accepted.Value.Method, accepted.Value.TypedName, accepted.Value.DrawnPng, unsignedHash);
        var sealedPdf = AgreementSealer.Seal(unsigned, details);
        var sealedHash = Convert.ToHexStringLower(SHA256.HashData(sealedPdf));

        await using var content = new MemoryStream(sealedPdf);
        var file = new FormFile(content, 0, sealedPdf.Length, "file", $"{contract.Title} (signed).pdf");
        await _commit.StoreAndCommitAsync(transaction, file, storageKey =>
            SaveAsync(candidate, contract, file, storageKey, details, sealedHash, now, ct), ct);

        var emailSent = await TrySendCopyAsync(candidate, contract.Title, sealedPdf);
        return Result.Success(new SignAgreementResponse(now, emailSent));
    }

    private async Task<int> SaveAsync(
        Candidate candidate, Contract contract, FormFile file, string storageKey, SealDetails details, string sealedHash, DateTimeOffset now, CancellationToken ct)
    {
        var document = new Document
        {
            DocumentTypeId = DocumentTypeIds.SignedContracts,
            CandidateId = candidate.Id,
            OriginalFileName = PdfUploadRules.DisplayName(file),
            ContentType = PdfUploadRules.ContentType,
            SizeBytes = file.Length,
            StorageKey = storageKey,
        };
        db.Documents.Add(document);
        db.ContractSignatures.Add(ContractSignature.Create(
            contract.Id, candidate.Id, document.Id, now, details.IpAddress, details.UserAgent, details.Method, details.TypedName,
            details.UnsignedSha256, sealedHash));

        // Two audit rows of different entities written together; the candidate's is a microsecond later so the history is ordered.
        var fromContract = contract.Status;
        contract.Sign(document.Id, now);
        db.AddContractTransition(contract, ContractAuditActions.ContractSigned, fromContract, AuditLog.CandidateActor, now);
        var from = candidate.Status;
        candidate.SignAgreement();
        db.AddCandidateTransition(
            candidate, CandidateAuditActions.AgreementSigned, from, AuditLog.CandidateActor, now.AddTicks(TimeSpan.TicksPerMicrosecond));
        return await db.SaveChangesAsync(ct);
    }

    private async Task<byte[]> ReadUnsignedAsync(Guid documentId, CancellationToken ct)
    {
        var storageKey = await db.Documents.AsNoTracking().Where(row => row.Id == documentId).Select(row => row.StorageKey).SingleAsync(ct);
        await using var stored = await storage.GetStreamAsync(storageKey, ct);
        using var buffer = new MemoryStream();
        await stored.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    /// <summary>
    /// The copy goes out after the commit: its failure must not undo the signing (AC-14.8). Not cancellable: the signing is
    /// done, so a client that has gone away must still get the email and not a half-reported result.
    /// </summary>
    private async Task<bool> TrySendCopyAsync(Candidate candidate, string title, byte[] sealedPdf)
    {
        try
        {
            var email = await tenantMail.RenderAsync(
                EmailTemplateKey.AgreementSigned, new Dictionary<string, string> { ["Name"] = candidate.FullName }, CancellationToken.None);
            await emailSender.SendAsync(
                nameof(EmailTemplateKey.AgreementSigned), candidate.Email, email.Subject!, email.Body, CancellationToken.None, [new EmailAttachment($"{title} (signed).pdf", sealedPdf)],
                await tenantMail.IdentityAsync(CancellationToken.None));
            return true;
        }
        catch (Exception exception)
        {
            // The entry never holds the address, which a provider's error can repeat.
            LogCopyNotSent(candidate.Id, EmailFailures.LogDetails(exception));
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The signed agreement of candidate {CandidateId} was not emailed ({Failure}); the signing stands.")]
    private partial void LogCopyNotSent(Guid candidateId, string failure);
}
