using System.Linq.Expressions;
using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>
/// Whose move it is on a candidate (AC-47.11 to 47.13): the one rule behind the list's tabs, the expired-link task and the
/// sidebar badge. Written as expressions so the database can count with them and the list can apply the same ones in memory.
/// </summary>
internal static class CandidateStages
{
    private static readonly List<CandidateStatus> Finished = [CandidateStatus.Active, CandidateStatus.Closed];

    /// <summary>Every candidate still on the way in (<c>Draft</c> is never stored).</summary>
    public static readonly IReadOnlyList<CandidateStatus> InProgress =
        [.. Enum.GetValues<CandidateStatus>().Except([CandidateStatus.Draft, .. Finished])];

    /// <summary>The link has expired where the candidate still needs it: only where the machine permits a resend.</summary>
    public static Expression<Func<Candidate, bool>> LinkExpired(DateTimeOffset now)
    {
        var statuses = Candidate.StatusesAllowingLinkResend.ToList();
        return candidate => statuses.Contains(candidate.Status) && candidate.TokenExpiresAt <= now;
    }

    /// <summary>HR has something to do: review, activate, or send a new link.</summary>
    public static Expression<Func<Candidate, bool>> NeedsYou(DateTimeOffset now)
    {
        var expired = LinkExpired(now);
        Expression<Func<Candidate, bool>> waitingForHr = candidate =>
            candidate.Status == CandidateStatus.PendingReview || candidate.Status == CandidateStatus.ReadyForActivation;
        var parameter = waitingForHr.Parameters[0];
        var expiredBody = new ReplaceParameter(expired.Parameters[0], parameter).Visit(expired.Body);
        return Expression.Lambda<Func<Candidate, bool>>(Expression.OrElse(waitingForHr.Body, expiredBody), parameter);
    }

    /// <summary>Onboarding is over: <c>Active</c> or <c>Closed</c>.</summary>
    public static Expression<Func<Candidate, bool>> IsFinished() => candidate => Finished.Contains(candidate.Status);

    /// <summary>Waiting for HR to activate.</summary>
    public static Expression<Func<Candidate, bool>> IsReadyToActivate() =>
        candidate => candidate.Status == CandidateStatus.ReadyForActivation;

    /// <summary>Still on the way in.</summary>
    public static Expression<Func<Candidate, bool>> IsInProgress()
    {
        var statuses = InProgress.ToList();
        return candidate => statuses.Contains(candidate.Status);
    }

    /// <summary>In progress and not HR's move: the next step is the candidate's.</summary>
    public static Expression<Func<Candidate, bool>> WaitingOnCandidate(DateTimeOffset now)
    {
        var inProgress = IsInProgress();
        var needsYou = NeedsYou(now);
        var parameter = inProgress.Parameters[0];
        var needsYouBody = new ReplaceParameter(needsYou.Parameters[0], parameter).Visit(needsYou.Body);
        return Expression.Lambda<Func<Candidate, bool>>(Expression.AndAlso(inProgress.Body, Expression.Not(needsYouBody)), parameter);
    }

    /// <summary>
    /// Which stages a candidate counts in, one 0 or 1 each, built from the rules above: a database sums them in one statement,
    /// so a candidate whose stage changes meanwhile is counted exactly once.
    /// </summary>
    public static Expression<Func<Candidate, StageFlags>> Flags(DateTimeOffset now)
    {
        var candidate = Expression.Parameter(typeof(Candidate), "candidate");
        MemberAssignment Flag(string name, Expression<Func<Candidate, bool>> rule) => Expression.Bind(
            typeof(StageFlags).GetProperty(name)!,
            Expression.Condition(
                new ReplaceParameter(rule.Parameters[0], candidate).Visit(rule.Body), Expression.Constant(1), Expression.Constant(0)));

        return Expression.Lambda<Func<Candidate, StageFlags>>(
            Expression.MemberInit(
                Expression.New(typeof(StageFlags)),
                Flag(nameof(StageFlags.NeedsYou), NeedsYou(now)),
                Flag(nameof(StageFlags.WaitingOnCandidate), WaitingOnCandidate(now)),
                Flag(nameof(StageFlags.Finished), IsFinished()),
                Flag(nameof(StageFlags.ReadyToActivate), IsReadyToActivate())),
            candidate);
    }

    /// <summary>The summaries of the candidates as of <paramref name="now"/>; the rules are compiled once for the whole list.</summary>
    public static IReadOnlyList<CandidateSummary> Summarise(IEnumerable<Candidate> candidates, DateTimeOffset now)
    {
        var linkExpired = LinkExpired(now).Compile();
        var needsYou = NeedsYou(now).Compile();
        var finished = IsFinished().Compile();
        return [.. candidates.Select(candidate => CandidateSummary.From(
            candidate,
            finished(candidate) ? CandidateStage.Finished
                : needsYou(candidate) ? CandidateStage.NeedsYou : CandidateStage.WaitingOnCandidate,
            linkExpired(candidate)))];
    }

    private sealed class ReplaceParameter(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}

/// <summary>What one candidate adds to each count of <see cref="CandidateStages.Flags"/>.</summary>
internal sealed class StageFlags
{
    public int NeedsYou { get; set; }

    public int WaitingOnCandidate { get; set; }

    public int Finished { get; set; }

    public int ReadyToActivate { get; set; }
}
