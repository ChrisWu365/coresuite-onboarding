using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>Why the portal refuses a request; the controller maps each to its HTTP status.</summary>
internal static class PortalErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "link_not_found", "This link is not valid.");

    // The codes "expired" and "locked" are the portal's documented 403 reasons; keep them stable.
    public static readonly Error Expired = new(ErrorKind.Forbidden, "expired", "This link has expired. Ask for a new one.");

    /// <summary>A rejected application: neutral on purpose, it says nothing about the candidate or why.</summary>
    public static readonly Error Closed = new(ErrorKind.Forbidden, "closed", "This application is closed.");

    public static readonly Error Locked = new(ErrorKind.Forbidden, "locked", "Your details have been submitted and can no longer be changed.");

    /// <summary>The agreement is shown only while the candidate is at its step (<c>ContractReady</c>).</summary>
    public static readonly Error NoAgreement = new(ErrorKind.Forbidden, "no_agreement", "There is no agreement to show.");

    /// <summary>The induction is open only while the candidate is in <c>ContractSigned</c>; its signed acknowledgement is shown from <c>ReadyForActivation</c>.</summary>
    public static readonly Error NoInduction = new(ErrorKind.Forbidden, "no_induction", "There is no Health and Safety induction to show.");

    /// <summary>The declaration is signed only after every locked version is completed.</summary>
    public static readonly Error InductionIncomplete = new(
        ErrorKind.Validation, "induction_incomplete", "Complete every Health and Safety document before signing the declaration.", "induction");

    /// <summary>The version is not one of the candidate's locked versions (or has no quiz / PDF to act on).</summary>
    public static readonly Error VersionNotFound = new(ErrorKind.NotFound, "hs_version_not_found", "This Health and Safety document is not part of your induction.");
}

/// <summary>
/// The one way the public endpoints reach a candidate: by the hash of the secret in the URL, never by id.
/// Whoever holds a token can therefore see and change that candidate only. Reads use the lookup below; changes
/// use <see cref="CandidateLocks.LockCandidateByTokenAsync"/>, which also serializes them.
/// </summary>
internal static class PortalAccess
{
    public static async Task<Candidate?> FindCandidateByTokenAsync(this HrDbContext db, string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var tokenHash = CandidateToken.Hash(token);
        return await db.Candidates.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.TokenHash == tokenHash, ct);
    }

    /// <summary>
    /// The reason the candidate may not edit through the portal right now, or null when they may (only while <c>Invited</c>
    /// and the link has not expired). <c>Locked</c> means the candidate is past editing: the summary (and in
    /// <c>ContractReady</c> the agreement) is what they may see. A link expires only for the statuses the candidate still
    /// acts in (<c>Invited</c>, <c>ContractReady</c>); a finished candidate's expired link shows nothing (<c>Locked</c>).
    /// </summary>
    public static Error? Denial(Candidate? candidate, DateTimeOffset now)
    {
        if (candidate is null)
        {
            return PortalErrors.NotFound;
        }

        // First of the 403s: a rejected candidate gets no summary and no new link, whatever the date.
        if (candidate.Status == CandidateStatus.Rejected)
        {
            return PortalErrors.Closed;
        }

        var acts = candidate.IsEditableByCandidate || candidate.Status == CandidateStatus.ContractReady;
        if (acts && candidate.IsTokenExpired(now))
        {
            return PortalErrors.Expired;
        }

        return candidate.IsEditableByCandidate ? null : PortalErrors.Locked;
    }

    /// <summary>
    /// The reason a candidate may not ask for a new link, or null when the request goes on to the entity (which refuses a
    /// link that still works). An expired link is exactly the case the endpoint serves, for every status the candidate still
    /// acts in; only the other refusals stop it here.
    /// </summary>
    public static Error? ResendDenial(Candidate? candidate, DateTimeOffset now)
    {
        var denial = Denial(candidate, now);
        // A signed candidate (step 3, the induction) still acts in the portal, so an expired link must be replaceable too.
        var acts = candidate is { Status: CandidateStatus.ContractReady or CandidateStatus.ContractSigned };
        return denial == PortalErrors.Expired || (denial == PortalErrors.Locked && acts) ? null : denial;
    }

    /// <summary>
    /// The reason the candidate may not read the agreement now, or null: the link works and the candidate is in
    /// <c>ContractReady</c>. Any other status has no agreement to show (<c>403 no_agreement</c>).
    /// </summary>
    public static Error? AgreementDenial(Candidate? candidate, DateTimeOffset now)
    {
        if (Denial(candidate, now) is { } denial && denial != PortalErrors.Locked)
        {
            return denial;
        }

        return candidate!.Status == CandidateStatus.ContractReady && !candidate.IsTokenExpired(now) ? null : PortalErrors.NoAgreement;
    }

    /// <summary>
    /// The reason the candidate may not download the signed agreement, or null: the candidate has signed
    /// (<c>ContractSigned</c> or later) and has not been rejected. A finished candidate's link expiry changes nothing for
    /// reads, as for the summary; any earlier status has no signed agreement (<c>403 no_agreement</c>).
    /// </summary>
    public static Error? SignedAgreementDenial(Candidate? candidate, DateTimeOffset now)
    {
        if (Denial(candidate, now) is { } denial && denial != PortalErrors.Locked)
        {
            return denial;
        }

        return candidate!.Status is CandidateStatus.ContractSigned or CandidateStatus.ReadyForActivation or CandidateStatus.Active
            ? null
            : PortalErrors.NoAgreement;
    }

    /// <summary>
    /// The reason the candidate may not use the induction (step 3) now, or null: the candidate is in <c>ContractSigned</c>
    /// and the link works. A rejected application is <c>closed</c>, an expired link <c>expired</c> (resend works as for the
    /// agreement), any other status <c>no_induction</c>. Unlike a finished candidate's reads, the induction acts, so expiry stops it.
    /// </summary>
    public static Error? InductionDenial(Candidate? candidate, DateTimeOffset now)
    {
        if (Denial(candidate, now) is { } denial && denial != PortalErrors.Locked)
        {
            return denial;
        }

        if (candidate!.Status != CandidateStatus.ContractSigned)
        {
            return PortalErrors.NoInduction;
        }

        return candidate.IsTokenExpired(now) ? PortalErrors.Expired : null;
    }

    /// <summary>
    /// The reason the candidate may not download the signed H&amp;S acknowledgement, or null: the candidate has signed
    /// (<c>ReadyForActivation</c> or <c>Active</c>) and has not been rejected. Link expiry changes nothing for reads, as for
    /// the signed agreement; any earlier status has none (<c>403 no_induction</c>).
    /// </summary>
    public static Error? HsAcknowledgementDenial(Candidate? candidate, DateTimeOffset now)
    {
        if (Denial(candidate, now) is { } denial && denial != PortalErrors.Locked)
        {
            return denial;
        }

        return candidate!.Status is CandidateStatus.ReadyForActivation or CandidateStatus.Active ? null : PortalErrors.NoInduction;
    }
}
