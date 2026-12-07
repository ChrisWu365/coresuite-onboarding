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

    /// <summary>The reason the candidate may not use the portal right now, or null when they may.</summary>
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

        // Checked before the expiry: after submitting, "already submitted" is the answer that helps, whatever the date.
        if (!candidate.IsEditableByCandidate)
        {
            return PortalErrors.Locked;
        }

        return candidate.IsTokenExpired(now) ? PortalErrors.Expired : null;
    }
}
