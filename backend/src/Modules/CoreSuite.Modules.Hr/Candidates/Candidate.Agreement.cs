using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// The employment agreement of a candidate: what it is merged from, who decides when, and the moves that follow its
/// generation. The generation itself (merge, PDF, contract row) is <c>AgreementGenerator</c>; it fires the moves here.
/// </summary>
public sealed partial class Candidate
{
    public static readonly Error PayRateRequired = OnboardingErrors.Invalid("payRate", "A pay rate is required.");

    public static readonly Error StartDateRequired = OnboardingErrors.Invalid("startDate", "A start date is required.");

    public static readonly Error StartDateAlreadySet = new(
        ErrorKind.Conflict, "start_date_already_set", "The start date was set at the invite and is not changed here.", "startDate");

    public static readonly Error StartDateInPast = OnboardingErrors.Invalid("startDate", "Start date must be today or later.");

    /// <summary>
    /// True when HR must look at the details before the agreement is generated: the recruiter asked for it, or the invite
    /// lacked the start date or pay rate the agreement is merged from (candidates from before the agreement flow), which
    /// HR supplies when approving.
    /// </summary>
    public bool NeedsReview => RequireReviewBeforeContract || StartDate is null || PayRate is null;

    /// <summary>Records that the candidate signed the agreement: <see cref="CandidateStatus.ContractReady"/> to <see cref="CandidateStatus.ContractSigned"/>.</summary>
    public void SignAgreement() => Machine.Fire(CandidateTrigger.SignAgreement);

    /// <summary>Records that the candidate signed the H&amp;S induction: <see cref="CandidateStatus.ContractSigned"/> to <see cref="CandidateStatus.ReadyForActivation"/>.</summary>
    public void CompleteInduction() => Machine.Fire(CandidateTrigger.CompleteInduction);

    /// <summary>The first, middle and last legal names joined by single spaces: what the agreement is merged with and what a typed signature must match.</summary>
    public string LegalFullName =>
        string.Join(' ', new[] { LegalFirstName, LegalMiddleName, LegalLastName }.Where(name => !string.IsNullOrWhiteSpace(name)));

    /// <summary>Throws unless the reviewer may approve now: only a <see cref="CandidateStatus.PendingReview"/> candidate.</summary>
    public void EnsureCanApprove()
    {
        if (Status != CandidateStatus.PendingReview)
        {
            throw InvalidTransition(Status, CandidateTrigger.GenerateAgreement);
        }
    }

    /// <summary>Replaces the pay rate while the candidate is in review and returns the previous one.</summary>
    public decimal? ChangePayRate(decimal payRate)
    {
        EnsureCanApprove();
        if (CheckPayRate(payRate) is { } error)
        {
            throw new DomainException(error);
        }

        var previous = PayRate;
        PayRate = payRate;
        return previous;
    }

    /// <summary>Sets the start date a candidate from before the agreement flow lacks; today or later.</summary>
    public void ProvideStartDate(DateOnly startDate, DateTimeOffset now)
    {
        EnsureCanApprove();
        if (StartDate is not null)
        {
            throw new DomainException(StartDateAlreadySet);
        }

        if (startDate < WorkCalendar.Today(now))
        {
            throw new DomainException(StartDateInPast);
        }

        StartDate = startDate;
    }

    /// <summary>Locks the template version for a candidate invited before versions were locked; refused when one is locked.</summary>
    public void LockTemplateVersion(Guid contractTemplateVersionId)
    {
        if (ContractTemplateVersionId is not null)
        {
            throw new InvalidOperationException("A contract template version is already locked.");
        }

        ContractTemplateVersionId = contractTemplateVersionId;
    }

    /// <summary>
    /// The values of every merge tag of the agreement. The candidate must have a pay rate and a start date (the invite
    /// requires them, and an older candidate is given them at the review before this is called).
    /// </summary>
    public IReadOnlyDictionary<string, string> MergeValues(DateOnly today)
    {
        var payRate = PayRate ?? throw new DomainException(PayRateRequired);
        var startDate = StartDate ?? throw new DomainException(StartDateRequired);
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [MergeTags.LegalFullName] = LegalFullName,
            [MergeTags.PreferredName] = FullName,
            [MergeTags.ResidentialAddress] = Address ?? string.Empty,
            [MergeTags.JobRole] = PositionTitle,
            [MergeTags.HourlyRate] = MergeTags.FormatRate(payRate),
            [MergeTags.StartDate] = MergeTags.FormatDate(startDate),
            [MergeTags.IrdNumber] = IrdNumber is { Length: 9 } ird ? $"{ird[..3]}-{ird[3..6]}-{ird[6..]}" : IrdNumber ?? string.Empty,
            [MergeTags.AgreementDate] = MergeTags.FormatDate(today),
        };
    }

    /// <summary>The agreement was generated right after the candidate's submission (no review): <c>DetailsSubmitted</c> to <c>ContractReady</c>.</summary>
    public void AgreementGeneratedOnSubmit()
    {
        if (Status != CandidateStatus.DetailsSubmitted)
        {
            throw InvalidTransition(Status, CandidateTrigger.GenerateAgreement);
        }

        Machine.Fire(CandidateTrigger.GenerateAgreement);
    }

    /// <summary>
    /// The agreement was generated after the review: <c>PendingReview</c> to <c>ContractReady</c>. The link the candidate
    /// holds is replaced (the new one is emailed), so it cannot be used to carry on from the review.
    /// </summary>
    public string AgreementGeneratedAfterReview(DateTimeOffset now)
    {
        EnsureCanApprove();
        Machine.Fire(CandidateTrigger.GenerateAgreement);
        return IssueToken(now);
    }
}
