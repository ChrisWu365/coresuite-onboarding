using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Scoring a quiz on the server and the read confirmation of a version without one (AC-16.3 to AC-16.5).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionQuizTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>A candidate at step 3 and the item of one fresh document with the default three-question quiz.</summary>
    private async Task<(Guid Id, string Token, InductionItem Item)> WithQuizAsync()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        await MandatoryDocumentAsync(admin, title);
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        return (id, token, (await client.GetInductionAsync(token)).Items.Single(item => item.Title == title));
    }

    private static async Task<QuizResultResponse> ResultAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<QuizResultResponse>())!;
    }

    private Task<CandidateHsVersion> RowAsync(Guid id, Guid versionId) =>
        factory.QueryAsync(db => db.CandidateHsVersions.AsNoTracking().SingleAsync(row => row.CandidateId == id && row.HsDocumentVersionId == versionId));

    [Fact]
    [Trait("AC", "AC-16.3")]
    public async Task A_wrong_answer_gives_the_score_and_the_wrong_question_numbers_and_the_candidate_retries_at_once()
    {
        var (id, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();

        using var failed = await client.PostQuizAsync(token, item.VersionId, await factory.AnswersWithOnlyAsync(item.VersionId, 2));
        var raw = await failed.Content.ReadAsStringAsync();
        var first = JsonSerializer.Deserialize<QuizResultResponse>(raw, JsonSerializerOptions.Web)!;
        using var second = await client.PostQuizAsync(token, item.VersionId, await factory.AnswersWithOnlyAsync(item.VersionId, 1, 2));
        var again = await ResultAsync(second);

        Assert.Equal((false, 1, 3, 1), (first.Passed, first.CorrectCount, first.QuestionCount, first.Attempts));
        Assert.Equal([1, 3], first.WrongQuestionNumbers);
        Assert.DoesNotContain("correct", raw.Replace("correctCount", string.Empty), StringComparison.OrdinalIgnoreCase);
        Assert.Equal((false, 2, 2), (again.Passed, again.CorrectCount, again.Attempts));
        Assert.Equal([3], again.WrongQuestionNumbers);
        var row = await RowAsync(id, item.VersionId);
        Assert.Equal((2, null, null), (row.QuizAttempts, row.CompletedAt, row.Completion));
        Assert.DoesNotContain(CandidateAuditActions.HsQuizPassed, await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-16.3")]
    public async Task Only_every_answer_right_passes_and_the_pass_is_stored_with_its_time_attempts_and_audit_row()
    {
        var (id, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();
        (await client.PostQuizAsync(token, item.VersionId, await factory.AnswersWithOnlyAsync(item.VersionId))).Dispose();
        var before = DateTimeOffset.UtcNow;

        var passed = await ResultAsync(await client.PostQuizAsync(token, item.VersionId, await factory.CorrectAnswersAsync(item.VersionId)));

        Assert.Equal((true, 3, 3, 2), (passed.Passed, passed.CorrectCount, passed.QuestionCount, passed.Attempts));
        Assert.Empty(passed.WrongQuestionNumbers);
        var row = await RowAsync(id, item.VersionId);
        Assert.Equal(HsCompletion.QuizPassed, row.Completion);
        Assert.InRange(row.CompletedAt!.Value, before.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
        var shown = (await client.GetInductionAsync(token)).Items.Single(row2 => row2.VersionId == item.VersionId);
        Assert.Equal((true, 2), (shown.Completed, shown.Attempts));
        var audit = Assert.Single(await factory.AuditLogsAsync(id), log => log.Action == CandidateAuditActions.HsQuizPassed);
        Assert.Equal(AuditLog.CandidateActor, audit.Actor);
    }

    [Fact]
    [Trait("AC", "AC-16.5")]
    public async Task Answering_a_completed_version_again_reads_as_completed_and_changes_nothing()
    {
        var (id, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();
        (await client.PostQuizAsync(token, item.VersionId, await factory.CorrectAnswersAsync(item.VersionId))).Dispose();
        var before = await RowAsync(id, item.VersionId);
        var audits = (await factory.AuditActionsAsync(id)).Count;

        var wrong = await ResultAsync(await client.PostQuizAsync(token, item.VersionId, await factory.AnswersWithOnlyAsync(item.VersionId)));
        var right = await ResultAsync(await client.PostQuizAsync(token, item.VersionId, await factory.CorrectAnswersAsync(item.VersionId)));

        Assert.All(new[] { wrong, right }, result => Assert.Equal((true, 1), (result.Passed, result.Attempts)));
        var after = await RowAsync(id, item.VersionId);
        Assert.Equal((before.QuizAttempts, before.CompletedAt, before.Completion), (after.QuizAttempts, after.CompletedAt, after.Completion));
        Assert.Equal(audits, (await factory.AuditActionsAsync(id)).Count);
    }

    [Theory]
    [Trait("AC", "AC-16.5")]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("negative")]
    [InlineData("too-high")]
    [InlineData("empty")]
    public async Task A_malformed_answer_is_refused_and_does_not_count_as_an_attempt(string kind)
    {
        var (id, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();
        var answers = kind switch
        {
            "missing" => new[] { 0, 0 },
            "extra" => [0, 0, 0, 0],
            "negative" => [0, -1, 0],
            "too-high" => [0, 0, 3],
            _ => [],
        };

        using var response = await client.PostQuizAsync(token, item.VersionId, answers);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "answers", "Give exactly one answer per question, each one of that question's options.");
        Assert.Equal(0, (await RowAsync(id, item.VersionId)).QuizAttempts);
    }

    [Fact]
    [Trait("AC", "AC-16.5")]
    public async Task A_body_without_answers_is_refused()
    {
        var (_, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(QuizUrl(token, item.VersionId), new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-16.4")]
    [Trait("AC", "AC-16.5")]
    public async Task A_version_without_a_quiz_is_completed_by_the_read_confirmation_and_refuses_a_quiz_answer()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        var document = await MandatoryDocumentAsync(admin, title);
        await factory.RemoveQuizAsync(document.Id);
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        var item = (await client.GetInductionAsync(token)).Items.Single(row => row.Title == title);
        var before = DateTimeOffset.UtcNow;

        using var quiz = await client.PostQuizAsync(token, item.VersionId, 0, 0, 0);
        using var read = await client.PostAsync(ReadUrl(token, item.VersionId), null);
        using var again = await client.PostAsync(ReadUrl(token, item.VersionId), null);

        Assert.False(item.HasQuiz);
        Assert.Empty(item.Questions);
        await AssertFieldErrorAsync(quiz, HttpStatusCode.BadRequest, "versionId", "This document has no quiz. Confirm that you have read it instead.");
        var done = (await read.Content.ReadFromJsonAsync<InductionItem>())!;
        Assert.True(done.Completed);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var row = await RowAsync(id, item.VersionId);
        Assert.Equal((HsCompletion.ReadConfirmed, 0), (row.Completion, row.QuizAttempts));
        Assert.InRange(row.CompletedAt!.Value, before.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Single(await factory.AuditActionsAsync(id), action => action == CandidateAuditActions.HsReadConfirmed);
    }

    [Fact]
    [Trait("AC", "AC-16.5")]
    public async Task A_read_confirmation_cannot_skip_a_quiz()
    {
        var (id, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(ReadUrl(token, item.VersionId), null);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "versionId", "This document has a quiz. Answer the quiz to complete it.");
        Assert.False((await RowAsync(id, item.VersionId)).IsCompleted);
        Assert.DoesNotContain(CandidateAuditActions.HsReadConfirmed, await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-16.3")]
    public async Task Simultaneous_answers_each_count_as_one_attempt()
    {
        var (id, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();
        var wrong = await factory.AnswersWithOnlyAsync(item.VersionId);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostQuizAsync(token, item.VersionId, wrong)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(5, (await RowAsync(id, item.VersionId)).QuizAttempts);
    }

    [Fact]
    [Trait("AC", "AC-16.4")]
    public async Task A_read_confirmation_waits_for_the_candidates_row_lock()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        var document = await MandatoryDocumentAsync(admin, title);
        await factory.RemoveQuizAsync(document.Id);
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        var item = (await client.GetInductionAsync(token)).Items.Single(row => row.Title == title);

        using var response = await factory.SendWhileCandidateLockedAsync(id, () => client.PostAsync(ReadUrl(token, item.VersionId), null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await RowAsync(id, item.VersionId)).IsCompleted);
    }

    [Fact]
    [Trait("AC", "AC-16.3")]
    public async Task An_answer_waits_for_the_candidates_row_lock()
    {
        var (id, token, item) = await WithQuizAsync();
        using var client = factory.CreateClient();
        var correct = await factory.CorrectAnswersAsync(item.VersionId);

        // A plain FOR UPDATE: the handler changes only the locked-version row, so a weaker lock would not hold it back.
        using var response = await factory.SendWhileCandidateLockedAsync(id, () => client.PostQuizAsync(token, item.VersionId, correct));

        Assert.True((await ResultAsync(response)).Passed);
    }
}
