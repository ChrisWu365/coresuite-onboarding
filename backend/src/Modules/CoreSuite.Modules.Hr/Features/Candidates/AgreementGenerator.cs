using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>What the generation leaves for the caller: the new link when the generation followed a review, otherwise nothing.</summary>
public sealed record GeneratedAgreement(string? NewToken);

/// <summary>
/// Generates a candidate's employment agreement, for the portal's submit and the admin's "Approve and generate" alike: the
/// locked template version is merged with the candidate's details, converted to PDF, stored as the candidate's document,
/// linked to a new contract that is <c>Sent</c> at once, and the candidate moves to <c>ContractReady</c>, all in the
/// caller's transaction.
/// </summary>
/// <remarks>
/// The caller has opened the transaction and holds the candidate's row lock, so two requests cannot generate two
/// agreements. The conversion runs before any file is stored: a converter failure leaves nothing behind.
/// The merge may wait for a parsing slot (<see cref="OfficeParsing"/>) while the caller's locks are held: it depends on what
/// those locks protect. A slot holder never needs them, the wait is bounded, and giving up (503) rolls the transaction back.
/// </remarks>
public sealed partial class AgreementGenerator(
    HrDbContext db, IFileStorageService storage, IPdfConverter converter, OfficeParsing parsing, ILogger<AgreementGenerator> logger)
{
    private readonly DocumentFileCommit _commit = new(storage);

    /// <param name="transaction">The caller's transaction, committed here once the rows are saved.</param>
    /// <param name="candidate">The locked candidate, <c>DetailsSubmitted</c> (submit) or <c>PendingReview</c> (approval).</param>
    /// <param name="actor">Who is recorded in the audit rows.</param>
    /// <param name="now">The moment of the request.</param>
    /// <param name="auditAction">The action of the candidate's audit row for the move to <c>ContractReady</c>.</param>
    /// <param name="auditReason">What the row records beyond the move (a changed pay rate), or null.</param>
    /// <param name="ct">Cancels the request up to the commit.</param>
    public async Task<Result<GeneratedAgreement>> GenerateAsync(
        IDbContextTransaction transaction, Candidate candidate, string actor, DateTimeOffset now, string auditAction, string? auditReason, CancellationToken ct)
    {
        var template = await (from version in db.ContractTemplateVersions.AsNoTracking()
                              where version.Id == candidate.ContractTemplateVersionId
                              join row in db.ContractTemplates.AsNoTracking() on version.ContractTemplateId equals row.Id
                              join document in db.Documents.AsNoTracking() on version.DocumentId equals document.Id
                              select new { row.Title, document.StorageKey }).SingleAsync(ct);

        var merged = await MergeAsync(template.StorageKey, candidate.MergeValues(WorkCalendar.Today(now)), ct);
        byte[] pdf;
        try
        {
            pdf = await converter.ConvertDocxToPdfAsync(merged, ct);
        }
        catch (PdfConversionException)
        {
            // Nothing is stored yet, and leaving the transaction uncommitted rolls the caller's changes back.
            return Result.Failure<GeneratedAgreement>(AgreementErrors.ConverterUnavailable);
        }

        await using var content = new MemoryStream(pdf);
        var file = new FormFile(content, 0, pdf.Length, "file", $"{template.Title}.pdf");
        var (token, replacedStorageKey) = await _commit.StoreAndCommitAsync(
            transaction, file, storageKey => SaveAsync(candidate, template.Title, file, storageKey, actor, now, auditAction, auditReason, ct), ct);

        if (replacedStorageKey is not null)
        {
            await DeleteReplacedFileAsync(candidate.Id, replacedStorageKey);
        }

        return Result.Success(new GeneratedAgreement(token));
    }

    private async Task<byte[]> MergeAsync(string storageKey, IReadOnlyDictionary<string, string> values, CancellationToken ct)
    {
        await using var stored = await storage.GetStreamAsync(storageKey, ct);
        using var buffer = new MemoryStream();
        await stored.CopyToAsync(buffer, ct);
        buffer.Position = 0;
        return await parsing.MergeAsync(buffer, values, ct);
    }

    private async Task<(string? Token, string? ReplacedStorageKey)> SaveAsync(
        Candidate candidate, string title, FormFile file, string storageKey, string actor, DateTimeOffset now, string auditAction, string? auditReason, CancellationToken ct)
    {
        // A document an administrator added of this type earlier is replaced: a candidate has one per type.
        var document = await db.Documents.SingleOrDefaultAsync(
            row => row.CandidateId == candidate.Id && row.DocumentTypeId == DocumentTypeIds.EmploymentContracts, ct);
        string? replacedStorageKey = null;
        if (document is null)
        {
            document = new Document
            {
                DocumentTypeId = DocumentTypeIds.EmploymentContracts,
                CandidateId = candidate.Id,
                OriginalFileName = PdfUploadRules.DisplayName(file),
                ContentType = PdfUploadRules.ContentType,
                SizeBytes = file.Length,
                StorageKey = storageKey,
            };
            db.Documents.Add(document);
        }
        else
        {
            replacedStorageKey = document.ReplaceContent(PdfUploadRules.DisplayName(file), PdfUploadRules.ContentType, file.Length, storageKey);
        }

        // Rows of one entity written in one transaction are spaced by a microsecond (what the column keeps): the history
        // is ordered by time, and ids made in the same millisecond do not say which came first.
        var next = now.AddTicks(TimeSpan.TicksPerMicrosecond);
        var contract = Contract.CreateForCandidate(candidate.Id, title, document.Id);
        db.Contracts.Add(contract);
        db.AddContractTransition(contract, ContractAuditActions.Created, null, actor, now);
        contract.Send(now, null);
        db.AddContractTransition(contract, ContractAuditActions.Sent, ContractStatus.ReadyToSend, actor, next);

        var from = candidate.Status;
        string? token = null;
        if (from == CandidateStatus.PendingReview)
        {
            token = candidate.AgreementGeneratedAfterReview(now);
        }
        else
        {
            candidate.AgreementGeneratedOnSubmit();
        }

        db.AddCandidateTransition(candidate, auditAction, from, actor, next, auditReason);
        await db.SaveChangesAsync(ct);
        return (token, replacedStorageKey);
    }

    private async Task DeleteReplacedFileAsync(Guid candidateId, string replacedStorageKey)
    {
        try
        {
            await storage.DeleteAsync(replacedStorageKey, CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The agreement is committed; what remains is an unreferenced (encrypted) file, reported for clean-up.
            LogReplacedFileNotDeleted(candidateId, exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The replaced contract file of candidate {CandidateId} could not be deleted from storage ({Failure}); it is no longer referenced.")]
    private partial void LogReplacedFileNotDeleted(Guid candidateId, string failure);
}
