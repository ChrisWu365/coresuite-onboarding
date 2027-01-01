using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>The contract template version a candidate is locked to.</summary>
/// <param name="ContractTemplateId">The template.</param>
/// <param name="Title">The template's title.</param>
/// <param name="Version">The locked version number.</param>
public sealed record LockedTemplate(Guid ContractTemplateId, string Title, int Version);

/// <summary>An H&amp;S document version a candidate is locked to at the invite.</summary>
/// <param name="HsDocumentId">The H&amp;S document.</param>
/// <param name="Title">The document's title.</param>
/// <param name="Version">The locked version number.</param>
/// <param name="HsDocumentVersionId">The locked version's id.</param>
/// <param name="Completion">How the candidate completed the version in the induction (<c>QuizPassed</c> or <c>ReadConfirmed</c>); <c>null</c> until completed.</param>
/// <param name="CompletedAt">When the version was completed (UTC); <c>null</c> until then.</param>
/// <param name="QuizAttempts">Quiz attempts so far (0 for a version without a quiz).</param>
public sealed record LockedHsVersion(
    Guid HsDocumentId, string Title, int Version, Guid HsDocumentVersionId, HsCompletion? Completion, DateTimeOffset? CompletedAt, int QuizAttempts);

/// <summary>The unsigned employment agreement generated for a candidate; download the PDF through the document content endpoint.</summary>
/// <param name="ContractId">The contract linked to the candidate.</param>
/// <param name="Title">The contract's title (the contract template's title).</param>
/// <param name="Status">The contract's status.</param>
/// <param name="Document">The generated PDF.</param>
/// <param name="GeneratedAt">When the agreement was generated (UTC).</param>
public sealed record CandidateAgreement(Guid ContractId, string Title, ContractStatus Status, DocumentResponse Document, DateTimeOffset GeneratedAt);

/// <summary>The evidence of the candidate's electronic signature; download the sealed PDF through the document content endpoint.</summary>
/// <param name="SignedAt">When the agreement was signed (UTC).</param>
/// <param name="SignedAtNz">The same moment in New Zealand time with its zone, e.g. <c>8 December 2026 14:05 NZDT</c>.</param>
/// <param name="IpAddressMasked">The address the signing request came from, partly hidden (IPv4: first two parts); <c>null</c> when the caller lacks <c>sensitive_data.read</c> (<c>Personal</c> is then in <c>withheld</c>). The full address comes from <c>POST api/admin/candidates/{id}/personal-details</c>.</param>
/// <param name="UserAgentMasked">The browser's user agent, partly hidden (first word only).</param>
/// <param name="Method"><c>Drawn</c> or <c>Typed</c>.</param>
/// <param name="TypedName">The typed signature; <c>null</c> when drawn.</param>
/// <param name="UnsignedSha256">SHA-256 (lowercase hex) of the unsigned agreement PDF.</param>
/// <param name="SignedSha256">SHA-256 (lowercase hex) of the sealed PDF.</param>
/// <param name="SignedDocumentId">The sealed PDF document.</param>
public sealed record CandidateSignatureResponse(
    DateTimeOffset SignedAt,
    string SignedAtNz,
    string? IpAddressMasked,
    string UserAgentMasked,
    SignatureMethod Method,
    string? TypedName,
    string UnsignedSha256,
    string SignedSha256,
    Guid SignedDocumentId);

/// <summary>What the invite and the generation fixed for a candidate, read together for the detail endpoint.</summary>
internal sealed record CandidateAgreementInfo(
    LockedTemplate? Template, IReadOnlyList<LockedHsVersion> HsDocuments, CandidateAgreement? Agreement, CandidateSignatureResponse? Signature,
    CandidateInduction? Induction);

/// <summary>The approval's answer: the candidate, and the new link the candidate continues with (shown once, like at the invite).</summary>
/// <param name="Candidate">The candidate after the approval.</param>
/// <param name="SubmissionUrl">The new link; the old one no longer works.</param>
/// <param name="ExpiresAt">When the new link expires (UTC).</param>
/// <param name="Email"><c>Sent</c> or <c>Failed</c>; after a failure the admin copies the link instead.</param>
/// <param name="EmailProblem">Why the email was not sent and what to do about it; <c>null</c> unless <c>Email</c> is <c>Failed</c>.</param>
public sealed record ApproveResponse(CandidateDetail Candidate, string SubmissionUrl, DateTimeOffset ExpiresAt, LinkEmailResult Email, string? EmailProblem);

internal static class AgreementErrors
{
    public static readonly Error ConverterUnavailable = new(
        ErrorKind.BadGateway, "agreement_generation_failed", "The agreement could not be generated right now, so nothing was changed. Try again in a moment.");

    public static readonly Error TemplateUnknown = new(
        ErrorKind.Validation, "contract_template_not_found", "The contract template does not exist.", "contractTemplateId");

    public static readonly Error TemplateInactive = new(
        ErrorKind.Conflict, "contract_template_inactive", "The contract template is inactive.", "contractTemplateId");

    public static readonly Error NoActiveTemplate = new(
        ErrorKind.Conflict, "no_active_contract_template", "There is no active contract template. Upload or reactivate one first.", "contractTemplateId");
}

internal static class CandidateAgreementQuery
{
    public static async Task<LockedTemplate?> LoadLockedTemplateAsync(this HrDbContext db, Guid? versionId, CancellationToken ct) =>
        versionId is null
            ? null
            : await (from version in db.ContractTemplateVersions.AsNoTracking()
                     where version.Id == versionId
                     join template in db.ContractTemplates.AsNoTracking() on version.ContractTemplateId equals template.Id
                     select new LockedTemplate(template.Id, template.Title, version.Version)).SingleAsync(ct);

    public static async Task<CandidateAgreementInfo> LoadAgreementInfoAsync(this HrDbContext db, Candidate candidate, CancellationToken ct)
    {
        var hs = await (from locked in db.CandidateHsVersions.AsNoTracking()
                        where locked.CandidateId == candidate.Id
                        join version in db.HsDocumentVersions.AsNoTracking() on locked.HsDocumentVersionId equals version.Id
                        join document in db.HsDocuments.AsNoTracking() on version.HsDocumentId equals document.Id
                        orderby document.Title, document.Id
                        select new LockedHsVersion(
                            document.Id, document.Title, version.Version, version.Id, locked.Completion, locked.CompletedAt, locked.QuizAttempts)).ToListAsync(ct);
        return new CandidateAgreementInfo(
            await db.LoadLockedTemplateAsync(candidate.ContractTemplateVersionId, ct), hs, await db.LoadAgreementAsync(candidate.Id, ct),
            await db.LoadSignatureAsync(candidate.Id, ct), await db.LoadInductionAsync(candidate.Id, ct));
    }

    public static async Task<CandidateInduction?> LoadInductionAsync(this HrDbContext db, Guid candidateId, CancellationToken ct)
    {
        var induction = await db.HsInductions.AsNoTracking().SingleOrDefaultAsync(row => row.CandidateId == candidateId, ct);
        return induction is null ? null : new CandidateInduction(
            induction.SignedAt, induction.SignedAtNz, SensitiveMask.Ip(induction.IpAddress), SensitiveMask.UserAgent(induction.UserAgent), induction.Method, induction.TypedName,
            induction.PdfSha256, induction.DocumentId);
    }

    public static async Task<CandidateSignatureResponse?> LoadSignatureAsync(this HrDbContext db, Guid candidateId, CancellationToken ct)
    {
        var signature = await db.ContractSignatures.AsNoTracking().SingleOrDefaultAsync(row => row.CandidateId == candidateId, ct);
        return signature is null ? null : new CandidateSignatureResponse(
            signature.SignedAt, WorkCalendar.FormatNz(signature.SignedAt), SensitiveMask.Ip(signature.IpAddress), SensitiveMask.UserAgent(signature.UserAgent), signature.Method,
            signature.TypedName, signature.UnsignedSha256, signature.SignedSha256, signature.SignedDocumentId);
    }

    public static async Task<CandidateAgreement?> LoadAgreementAsync(this HrDbContext db, Guid candidateId, CancellationToken ct) =>
        await (from contract in db.Contracts.AsNoTracking()
               where contract.CandidateId == candidateId
               join document in db.Documents.AsNoTracking() on contract.UnsignedDocumentId equals document.Id
               join type in db.DocumentTypes.AsNoTracking() on document.DocumentTypeId equals type.Id
               select new CandidateAgreement(
                   contract.Id, contract.Title, contract.Status, DocumentResponse.From(document, type), contract.CreatedAt)).SingleOrDefaultAsync(ct);
}
