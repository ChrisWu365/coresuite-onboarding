using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>The candidate's own way back in when the emailed link has expired.</summary>
public sealed partial class Candidate
{
    /// <summary>Why a resend is refused while the link still works; the candidate keeps using it.</summary>
    public static readonly Error LinkStillValid = new(
        ErrorKind.Conflict, "link_still_valid", "The current link has not expired yet.", "token");

    /// <summary>
    /// The statuses whose machine permits <see cref="CandidateTrigger.ResendLink"/>: where an expired link still matters. Read from
    /// the machine itself, so a change to its rules cannot leave a second list behind (the dashboard filters by it).
    /// </summary>
    // The probe fires on a default instance, so it is valid only while ResendLink has no guard on candidate state (a guard
    // would be evaluated against empty fields). The pin test in CandidateLinkLifecycleTests fails when that stops being true.
    public static readonly IReadOnlyList<CandidateStatus> StatusesAllowingLinkResend =
        [.. Enum.GetValues<CandidateStatus>().Where(status => new Candidate { Status = status }.Machine.CanFire(CandidateTrigger.ResendLink))];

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
