using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>The values of a corrected invitation; a missing pay rate or start date keeps the stored one.</summary>
public sealed record InvitationCorrection(string FullName, string Email, string PositionTitle, decimal? PayRate, DateOnly? StartDate);

/// <summary>HR's correction of what it typed at the invite, while the candidate is still <c>Invited</c>.</summary>
public sealed partial class Candidate
{
    /// <summary>Throws unless the invitation may be corrected now.</summary>
    public void EnsureCanCorrectInvitation() => EnsureCanFire(CandidateTrigger.CorrectInvitation);

    /// <summary>
    /// Applies the correction and returns the names of the fields that changed (none: nothing was assigned). Everything is checked
    /// before the first value is assigned. A start date is checked against <paramref name="today"/> only when it changes, so an
    /// invitation whose start date has passed can still have its other fields corrected.
    /// </summary>
    public IReadOnlyList<string> CorrectInvitation(InvitationCorrection correction, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(correction);
        EnsureCanCorrectInvitation();
        var name = Required(correction.FullName, NameMaxLength, nameof(correction));
        var email = Required(correction.Email, EmailMaxLength, nameof(correction));
        var title = Required(correction.PositionTitle, PositionTitleMaxLength, nameof(correction));
        var payRate = correction.PayRate ?? PayRate;
        var startDate = correction.StartDate ?? StartDate;
        if (correction.PayRate is { } rate && CheckPayRate(rate) is { } error)
        {
            throw new DomainException(error);
        }

        if (startDate != StartDate && startDate < today)
        {
            throw new DomainException(StartDateInPast);
        }

        // The names are those of the request fields; the history shows them and never the values.
        var changed = new List<(bool Changed, string Field)>
        {
            (name != FullName, "fullName"),
            (email != Email, "email"),
            (title != PositionTitle, "positionTitle"),
            (payRate != PayRate, "payRate"),
            (startDate != StartDate, "startDate"),
        }.Where(entry => entry.Changed).Select(entry => entry.Field).ToList();
        if (changed.Count == 0)
        {
            return changed;
        }

        Machine.Fire(CandidateTrigger.CorrectInvitation);
        (FullName, Email, PositionTitle, PayRate, StartDate) = (name, email, title, payRate, startDate);
        return changed;
    }
}
