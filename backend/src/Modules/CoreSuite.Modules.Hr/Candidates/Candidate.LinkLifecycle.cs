using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>The candidate's own way back in when the emailed link has expired.</summary>
public sealed partial class Candidate
{
    /// <summary>Why a resend is refused while the link still works; the candidate keeps using it.</summary>
    public static readonly Error LinkStillValid = new(
        ErrorKind.Conflict, "link_still_valid", "The current link has not expired yet.", "token");

    /// <summary>
    /// Replaces an expired link at the candidate's request. The state machine allows it only while the candidate may
    /// still edit; a valid link is never replaced, so a stolen address of this endpoint cannot be used to invalidate it.
    /// </summary>
    public string ResendExpiredLink(DateTimeOffset now)
    {
        EnsureCanFire(CandidateTrigger.ResendLink);
        if (!IsTokenExpired(now))
        {
            throw new DomainException(LinkStillValid);
        }

        Machine.Fire(CandidateTrigger.ResendLink);
        return IssueToken(now);
    }
}
