using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The four review endpoints: start review, request changes, approve, reject.</summary>
[Collection(SharedApiDefinition.Name)]
public class CandidateReviewTransitionTests(ApiFactory factory)
{
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    /// <summary>For each endpoint: the only status it works from, where it leads, its trigger and its audit action.</summary>
    private static readonly Dictionary<string, (CandidateStatus From, CandidateStatus To, string Trigger, string AuditAction)> Rules = new()
    {
        [StartReview] = (CandidateStatus.Submitted, CandidateStatus.PendingReview, "StartReview", CandidateAuditActions.ReviewStarted),
        [RequestChanges] = (CandidateStatus.PendingReview, CandidateStatus.ChangesRequested, "RequestChanges", CandidateAuditActions.ChangesRequested),
        [Approve] = (CandidateStatus.PendingReview, CandidateStatus.Approved, "Approve", CandidateAuditActions.Approved),
        [Reject] = (CandidateStatus.PendingReview, CandidateStatus.Rejected, "Reject", CandidateAuditActions.Rejected),
    };

    public static TheoryData<string, CandidateStatus> IllegalTransitions()
    {
        var data = new TheoryData<string, CandidateStatus>();
        foreach (var (transition, rule) in Rules)
        {
            foreach (var status in Enum.GetValues<CandidateStatus>().Where(status => status != rule.From))
            {
                data.Add(transition, status);
            }
        }

        return data;
    }

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData(StartReview, null)]
    [InlineData(Approve, null)]
    [InlineData(RequestChanges, "Phone number is missing a digit.")]
    [InlineData(Reject, "The position has been filled.")]
    public async Task A_legal_transition_returns_200_with_the_detail_and_writes_the_audit_row(string transition, string? reason)
    {
        var rule = Rules[transition];
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, rule.From);
        var before = DateTimeOffset.UtcNow;

        // The reason is sent with surrounding blanks: it is stored and reported trimmed.
        using var response = await PostReviewAsync(admin, id, transition, reason is null ? null : new { reason = $"  {reason}  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = (await response.Content.ReadFromJsonAsync<CandidateDetail>())!;
        Assert.Equal(id, detail.Id);
        Assert.Equal(rule.To, detail.Status);
        Assert.Equal(reason, detail.ReviewNote);
        // The detail is the full one, with the decrypted personal fields.
        Assert.Equal(Submission.Phone, detail.Phone);
        Assert.Equal(Submission.DateOfBirth, detail.DateOfBirth);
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

        await AssertFieldErrorAsync(
            response, HttpStatusCode.Conflict, "status", $"'{Rules[transition].Trigger}' is not allowed while the candidate is {from}.");
        var row = await factory.CandidateAsync(id);
        Assert.Equal(from, row.Status);
        Assert.Equal(noteBefore, row.ReviewNote);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Theory]
    [InlineData(RequestChanges)]
    [InlineData(Reject)]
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
    [InlineData(Reject)]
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
    [InlineData(StartReview)]
    [InlineData(RequestChanges)]
    [InlineData(Approve)]
    [InlineData(Reject)]
    public async Task An_unknown_candidate_returns_404(string transition)
    {
        using var admin = await AdminAsync();

        using var response = await PostReviewAsync(admin, Guid.NewGuid(), transition, BodyFor(transition));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Requesting_changes_reopens_the_link_and_resubmitting_clears_the_note()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.Submitted, wizardComplete: true);
        using var anonymous = factory.CreateClient();

        using var review = await PostReviewAsync(admin, id, StartReview, null);
        using var changes = await PostReviewAsync(admin, id, RequestChanges, new { reason = "Address is incomplete." });
        using var resubmit = await PostSubmitAsync(anonymous, token);
        using var secondReview = await PostReviewAsync(admin, id, StartReview, null);
        using var approve = await PostReviewAsync(admin, id, Approve, null);

        Assert.All(new[] { review, changes, resubmit, secondReview, approve }, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var detail = (await approve.Content.ReadFromJsonAsync<CandidateDetail>())!;
        Assert.Equal(CandidateStatus.Approved, detail.Status);
        Assert.Null(detail.ReviewNote);
        Assert.Equal(
            [
                CandidateAuditActions.Created, CandidateAuditActions.ReviewStarted, CandidateAuditActions.ChangesRequested,
                CandidateAuditActions.Submitted, CandidateAuditActions.ReviewStarted, CandidateAuditActions.Approved,
            ],
            detail.History.Select(entry => entry.Action));
        Assert.Equal("Address is incomplete.", detail.History[2].Reason);
        Assert.Equal(AuditLog.CandidateActor, detail.History[3].Actor);
    }
}
