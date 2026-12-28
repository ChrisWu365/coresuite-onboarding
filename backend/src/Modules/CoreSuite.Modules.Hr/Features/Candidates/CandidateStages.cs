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

    /// <summary>The summaries of the candidates as of <paramref name="now"/>; the rules are compiled once for the whole list.</summary>
    public static IReadOnlyList<CandidateSummary> Summarise(IEnumerable<Candidate> candidates, DateTimeOffset now)
    {
        var linkExpired = LinkExpired(now).Compile();
        var needsYou = NeedsYou(now).Compile();
        return [.. candidates.Select(candidate => CandidateSummary.From(
            candidate,
            Finished.Contains(candidate.Status) ? CandidateStage.Finished
                : needsYou(candidate) ? CandidateStage.NeedsYou : CandidateStage.WaitingOnCandidate,
            linkExpired(candidate)))];
    }

    private sealed class ReplaceParameter(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
