using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>What became of one candidate job at send time.</summary>
public enum CompletionSendResult
{
    Sent,
    NotEligible,

    /// <summary>The candidate was closed: the email is no longer wanted.</summary>
    Closed,
}

/// <summary>
/// Sends the completion email of one candidate job (AC-16.12): the recipient is read from the candidate and the files from
/// storage at send time, so a job holds no address and no copy. One email per call, because the attachments make it too
/// big for a batch.
/// </summary>
public sealed class OnboardingCompleteSender(HrDbContext db, IFileStorageService storage, IEmailSender emailSender, TenantMail tenantMail)
{
    /// <summary>Stored as the job's last error when the candidate is gone or left the statuses that have finished the onboarding.</summary>
    public const string NotEligibleCode = "candidate_not_eligible";

    /// <summary>
    /// What the attachments may add up to. Resend caps a whole email at 40 MB and the base64 encoding of attachments adds
    /// a third on top of the file sizes; the margin keeps a full email under the cap.
    /// </summary>
    public const long MaxAttachmentBytes = 35L * 1024 * 1024;

    /// <summary>Appended when an H&amp;S PDF did not fit; one fixed sentence (human decision, Gate 1b).</summary>
    public const string OmittedNotice =
        "Some of the Health and Safety documents were too large to attach. You can find them in your onboarding portal.";

    // Finished means signed: ReadyForActivation, or Active after the interim conversion (AC-16.15).
    private static bool IsEligible(Candidate candidate) =>
        candidate.Status is CandidateStatus.ReadyForActivation or CandidateStatus.Active;

    /// <summary>Sends the job's email, or throws; the caller records the outcome. Nothing is sent unless the result is <c>Sent</c>.</summary>
    public async Task<CompletionSendResult> SendAsync(EmailOutboxItem job, CancellationToken ct)
    {
        // Share lock: a conversion waits until this send's transaction ends, so the candidate cannot change under it.
        var candidate = await db.LockCandidateForUseAsync(job.CandidateId!.Value, ct);
        if (candidate?.Status == CandidateStatus.Closed)
        {
            return CompletionSendResult.Closed;
        }

        if (candidate is null || !IsEligible(candidate))
        {
            return CompletionSendResult.NotEligible;
        }

        var (attachments, omitted) = await LoadAttachmentsAsync(candidate.Id, ct);
        var email = await tenantMail.RenderAsync(
            EmailTemplateKey.OnboardingComplete, new Dictionary<string, string> { ["Name"] = candidate.FullName }, ct);
        var body = omitted ? $"{email.Body}\n\n{OmittedNotice}" : email.Body;
        await emailSender.SendAsync(nameof(EmailTemplateKey.OnboardingComplete), candidate.Email, email.Subject!, body, ct, attachments, await tenantMail.IdentityAsync(ct));
        return CompletionSendResult.Sent;
    }

    // Order matters when the cap bites: the signed agreement and the signed acknowledgement always go, then the H&S PDFs in
    // title order until one does not fit; that one and every later one are left out.
    private async Task<(List<EmailAttachment> Attachments, bool Omitted)> LoadAttachmentsAsync(Guid candidateId, CancellationToken ct)
    {
        var signedAgreement = await db.ContractSignatures.AsNoTracking().Where(row => row.CandidateId == candidateId)
            .Select(row => row.SignedDocumentId).SingleAsync(ct);
        var acknowledgement = await db.HsInductions.AsNoTracking().Where(row => row.CandidateId == candidateId)
            .Select(row => row.DocumentId).SingleAsync(ct);
        var attachments = new List<EmailAttachment>
        {
            await ReadAsync(signedAgreement, ct),
            await ReadAsync(acknowledgement, ct),
        };
        var total = attachments.Sum(attachment => (long)attachment.Content.Length);

        var omitted = false;
        foreach (var row in await db.LoadLockedAsync(candidateId, track: false, ct))
        {
            var guide = await ReadAsync(row.Version.DocumentId, ct);
            if (omitted || total + guide.Content.Length > MaxAttachmentBytes)
            {
                omitted = true;
                continue;
            }

            attachments.Add(guide);
            total += guide.Content.Length;
        }

        return (attachments, omitted);
    }

    private async Task<EmailAttachment> ReadAsync(Guid documentId, CancellationToken ct)
    {
        var document = await db.Documents.AsNoTracking().SingleAsync(row => row.Id == documentId, ct);
        await using var stored = await storage.GetStreamAsync(document.StorageKey, ct);
        using var buffer = new MemoryStream();
        await stored.CopyToAsync(buffer, ct);
        return new EmailAttachment(document.OriginalFileName, buffer.ToArray(), document.ContentType);
    }
}
