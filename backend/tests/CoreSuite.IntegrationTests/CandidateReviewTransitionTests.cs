using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The review endpoints: request changes, approve (its success path is in <c>CandidateApproveTests</c>) and close.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateReviewTransitionTests(ApiFactory factory)
{
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    /// <summary>For each endpoint: the only status it works from, where it leads, its trigger and its audit action.</summary>
    private static readonly Dictionary<string, (CandidateStatus From, CandidateStatus To, string Trigger, string AuditAction)> Rules = new()
    {
        [RequestChanges] = (CandidateStatus.PendingReview, CandidateStatus.Invited, "RequestChanges", CandidateAuditActions.ChangesRequested),
        [Approve] = (CandidateStatus.PendingReview, CandidateStatus.ContractReady, "GenerateAgreement", CandidateAuditActions.Approved),
        [Close] = (CandidateStatus.PendingReview, CandidateStatus.Closed, "Close", CandidateAuditActions.Closed),
    };

    public static TheoryData<string, CandidateStatus> IllegalTransitions()
    {
        var data = new TheoryData<string, CandidateStatus>();
        foreach (var (transition, rule) in Rules)
        {
            // Draft is only the entity's starting point and is never stored, so no candidate can be put there.
            foreach (var status in Enum.GetValues<CandidateStatus>().Where(status => status != rule.From && status != CandidateStatus.Draft
                // Closing is also legal from these two (AC-46.1, CandidateCloseTests); a signed candidate is closed with an outcome, and
                // a reason alone is 400 there (AC-46.7, CandidateSignedCloseTests).
                && !(transition == Close && status is CandidateStatus.Invited or CandidateStatus.ContractReady
                    or CandidateStatus.ContractSigned or CandidateStatus.ReadyForActivation)))
            {
                data.Add(transition, status);
            }
        }

        return data;
    }

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData(RequestChanges, "Phone number is missing a digit.")]
    [InlineData(Close, "The position has been filled.")]
    public async Task A_legal_transition_returns_200_with_the_detail_and_writes_the_audit_row(string transition, string? reason)
    {
        var rule = Rules[transition];
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, rule.From);
        var before = DateTimeOffset.UtcNow;

        // The reason is sent with surrounding blanks: it is stored and reported trimmed.
        using var response = await PostReviewAsync(admin, id, transition, reason is null ? null : new { reason = $"  {reason}  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await ReadDecisionAsync(response, transition);
        Assert.Equal(id, detail.Id);
        Assert.Equal(rule.To, detail.Status);
        Assert.Equal(reason, detail.ReviewNote);
        // The detail is the full one, with the decrypted personal fields.
        Assert.Equal(Submission.Phone, detail.Phone);
        Assert.Equal(Masked.Date(Submission.DateOfBirth!.Value), detail.DateOfBirthMasked);
        Assert.NotNull(detail.SubmittedAt);

        var row = await factory.CandidateAsync(id);
        Assert.Equal(rule.To, row.Status);
        Assert.Equal(reason, row.ReviewNote);

        // One audit row, by the signed-in administrator, with both statuses and the reason.
        var logs = await factory.AuditLogsAsync(id);
        Assert.Equal([CandidateAuditActions.Created, rule.AuditAction], logs.Select(log => log.Action));
        var log = logs[^1];
        Assert.Equal(AuditLog.CandidateEntity, log.EntityType);
        Assert.Equal(rule.From.ToString(), log.FromStatus);
        Assert.Equal(rule.To.ToString(), log.ToStatus);
        Assert.Equal(reason, log.Reason);
        Assert.True(Guid.TryParse(log.Actor, out _));
        Assert.Equal(row.CreatedBy, log.Actor);
        Assert.Equal(row.UpdatedBy, log.Actor);
        Assert.InRange(log.OccurredAt, before - ClockTolerance, DateTimeOffset.UtcNow + ClockTolerance);

        // The response already carries that entry as the last one of the history.
        var last = detail.History[^1];
        Assert.Equal(rule.AuditAction, last.Action);
        Assert.Equal(rule.From.ToString(), last.FromStatus);
        Assert.Equal(rule.To.ToString(), last.ToStatus);
        Assert.Equal(reason, last.Reason);
        Assert.Equal(log.Actor, last.Actor);
    }

    [Theory]
    [MemberData(nameof(IllegalTransitions))]
    public async Task A_transition_from_a_wrong_status_returns_409_and_changes_nothing(string transition, CandidateStatus from)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, from);
        var noteBefore = (await factory.CandidateAsync(id)).ReviewNote;

        using var response = await PostReviewAsync(admin, id, transition, BodyFor(transition, "A new reason."));

        var message = (transition, from) switch
        {
            (Close, CandidateStatus.Active) => "This candidate was already activated and can no longer be closed.",
            (Close, CandidateStatus.Closed) => "This candidate is already closed.",
            _ => $"'{Rules[transition].Trigger}' is not allowed while the candidate is {from}.",
        };
        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", message);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(from, row.Status);
        Assert.Equal(noteBefore, row.ReviewNote);
        // An activated candidate's history ends with its activation; the refused decision added nothing to it.
        Assert.Equal(from == CandidateStatus.Active ? [CandidateAuditActions.Created, CandidateAuditActions.Activated] : [CandidateAuditActions.Created],
            await factory.AuditActionsAsync(id));
    }

    [Theory]
    [InlineData(RequestChanges)]
    [InlineData(Close)]
    public async Task A_missing_blank_or_too_long_reason_returns_400_and_changes_nothing(string transition)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);

        foreach (var body in new object[] { new { }, new { reason = (string?)null }, new { reason = string.Empty }, new { reason = "   " } })
        {
            using var missing = await PostReviewAsync(admin, id, transition, body);
            await AssertFieldErrorAsync(missing, HttpStatusCode.BadRequest, "reason", "Reason is required.");
        }

        using var tooLong = await PostReviewAsync(admin, id, transition, new { reason = new string('x', Candidate.ReviewNoteMaxLength + 1) });
        await AssertFieldErrorAsync(tooLong, HttpStatusCode.BadRequest, "reason", "Reason must be at most 1000 characters.");

        var row = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.PendingReview, row.Status);
        Assert.Null(row.ReviewNote);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Theory]
    [InlineData(RequestChanges)]
    [InlineData(Close)]
    public async Task A_reason_of_exactly_1000_characters_is_accepted(string transition)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var reason = new string('x', Candidate.ReviewNoteMaxLength);

        using var response = await PostReviewAsync(admin, id, transition, new { reason });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(reason, (await factory.CandidateAsync(id)).ReviewNote);
        Assert.Equal(reason, (await factory.AuditLogsAsync(id))[^1].Reason);
    }

    [Theory]
    [InlineData(RequestChanges)]
    [InlineData(Approve)]
    [InlineData(Close)]
    public async Task An_unknown_candidate_returns_404(string transition)
    {
        using var admin = await AdminAsync();

        using var response = await PostReviewAsync(admin, Guid.NewGuid(), transition, BodyFor(transition));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    [Trait("AC", "AC-13.14")]
    public async Task Requesting_changes_reopens_the_link_and_resubmitting_goes_back_to_review()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview, wizardComplete: true);
        using var anonymous = factory.CreateClient();
        await factory.ExpireLinkAsync(id);

        using var changes = await PostReviewAsync(admin, id, RequestChanges, new { reason = "Address is incomplete." });
        var newToken = factory.EmailedTokens((await factory.CandidateAsync(id)).Email)[^1];
        using var old = await anonymous.GetAsync($"{PortalUrl}/{token}");
        var form = await anonymous.GetAsync($"{PortalUrl}/{newToken}");
        using var resubmit = await PostSubmitAsync(anonymous, newToken);

        Assert.Equal(HttpStatusCode.OK, changes.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        var detail = await ReadDecisionAsync(changes, RequestChanges);
        Assert.Equal(CandidateStatus.Invited, detail.Status);
        Assert.True(detail.TokenExpiresAt > DateTimeOffset.UtcNow.AddDays(6));
        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
        Assert.Contains("Address is incomplete.", await form.Content.ReadAsStringAsync());
        // The wizard was filled by the helper; the proof of the right to work is a row without a file: submitting works.
        Assert.Equal(HttpStatusCode.OK, resubmit.StatusCode);
        Assert.Equal(CandidateStatus.PendingReview, (await factory.CandidateAsync(id)).Status);
    }
}
