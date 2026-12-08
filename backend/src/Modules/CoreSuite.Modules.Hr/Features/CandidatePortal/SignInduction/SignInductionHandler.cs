using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignInduction;

/// <summary>
/// Signs the H&amp;S declaration: builds the acknowledgement PDF, stores it, writes the induction row, moves the candidate to
/// <c>ReadyForActivation</c> and queues the completion email, all in one transaction under the candidate's row lock.
/// </summary>
/// <remarks>
/// The PDF is built before any file or row is written, so a failure (an unreadable stored H&amp;S file, a PDF error) throws out
/// of the request and the uncommitted transaction rolls back: nothing is left and signing again works (AC-16.11). The lock
/// makes a second concurrent request wait, then meet <c>ReadyForActivation</c> and be refused (AC-16.10). The email job is
/// queued in the same save, so it exists exactly when the signing committed.
/// </remarks>
public sealed class SignInductionHandler(HrDbContext db, IFileStorageService storage)
{
    private readonly DocumentFileCommit _commit = new(storage);

    public async Task<Result<SignInductionResponse>> HandleAsync(
        string token, SignInductionRequest request, string ipAddress, string userAgent, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.InductionDenial(candidate, now) is { } denial)
        {
            return Result.Failure<SignInductionResponse>(denial);
        }

        var accepted = SignatureRules.Validate(request, candidate!.LegalFullName);
        if (accepted.IsFailure)
        {
            return Result.Failure<SignInductionResponse>(accepted.Error);
        }

        // One normalised value for the PDF and the row, so the two never disagree.
        ipAddress = string.IsNullOrWhiteSpace(ipAddress) ? SigningClient.UnknownAddress : ipAddress.Trim();
        userAgent = userAgent.Length > ContractSignature.UserAgentMaxLength ? userAgent[..ContractSignature.UserAgentMaxLength] : userAgent;

        var locked = await db.LoadLockedAsync(candidate.Id, track: false, ct);
        if (locked.Any(row => !row.Locked.IsCompleted))
        {
            return Result.Failure<SignInductionResponse>(PortalErrors.InductionIncomplete);
        }

        var pdf = HsAcknowledgementPdf.Build(new AcknowledgementDetails(
            candidate.LegalFullName, candidate.Email, await AcknowledgedAsync(locked, ct), now, ipAddress, userAgent,
            accepted.Value.Method, accepted.Value.TypedName, accepted.Value.DrawnPng));
        var pdfHash = Convert.ToHexStringLower(SHA256.HashData(pdf));

        await using var content = new MemoryStream(pdf);
        var file = new FormFile(content, 0, pdf.Length, "file", "Health and Safety acknowledgement.pdf");
        await _commit.StoreAndCommitAsync(transaction, file, storageKey =>
            SaveAsync(candidate, file, storageKey, ipAddress, userAgent, accepted.Value, pdfHash, now, ct), ct);
        return Result.Success(new SignInductionResponse(now));
    }

    private async Task<int> SaveAsync(
        Candidate candidate, FormFile file, string storageKey, string ipAddress, string userAgent, AcceptedSignature signature,
        string pdfHash, DateTimeOffset now, CancellationToken ct)
    {
        var document = new Document
        {
            DocumentTypeId = DocumentTypeIds.HsAcknowledgements,
            CandidateId = candidate.Id,
            OriginalFileName = PdfUploadRules.DisplayName(file),
            ContentType = PdfUploadRules.ContentType,
            SizeBytes = file.Length,
            StorageKey = storageKey,
        };
        db.Documents.Add(document);
        db.HsInductions.Add(HsInduction.Create(
            candidate.Id, document.Id, now, ipAddress, userAgent, signature.Method, signature.TypedName, pdfHash));

        var from = candidate.Status;
        candidate.CompleteInduction();
        db.AddCandidateTransition(candidate, CandidateAuditActions.InductionSigned, from, AuditLog.CandidateActor, now.AddTicks(TimeSpan.TicksPerMicrosecond));
        db.QueueOnboardingComplete(candidate.Id, now);
        return await db.SaveChangesAsync(ct);
    }

    // The hash is of the stored file, so the acknowledgement names exactly the bytes the candidate was shown.
    private async Task<List<AcknowledgedVersion>> AcknowledgedAsync(List<LockedVersionRow> locked, CancellationToken ct)
    {
        var documentIds = locked.Select(row => row.Version.DocumentId).ToList();
        var keys = await db.Documents.AsNoTracking().Where(document => documentIds.Contains(document.Id))
            .ToDictionaryAsync(document => document.Id, document => document.StorageKey, ct);
        var versions = new List<AcknowledgedVersion>(locked.Count);
        foreach (var row in locked)
        {
            await using var stored = await storage.GetStreamAsync(keys[row.Version.DocumentId], ct);
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stored, ct));
            versions.Add(new AcknowledgedVersion(
                row.Title, row.Version.Version, hash, row.Locked.Completion!.Value, row.Locked.CompletedAt!.Value, row.Locked.QuizAttempts));
        }

        return versions;
    }
}
