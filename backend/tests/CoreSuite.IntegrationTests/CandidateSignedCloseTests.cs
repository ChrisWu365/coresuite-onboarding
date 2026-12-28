using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.SignedCloseKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The close request for a candidate who has signed the agreement (slice 49).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateSignedCloseTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field, string? message = null)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out var messages), errors.ToString());
        if (message is not null)
        {
            Assert.Equal(message, messages[0].GetString());
        }
    }

    [Fact]
    [Trait("AC", "AC-46.8")]
    [Trait("AC", "AC-46.12")]
    public async Task A_withdrawal_is_recorded_and_the_signed_agreement_stays_signed_and_downloadable()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);
        var today = NzToday();

        var detail = await CloseOkAsync(admin, id, Withdrawal(today, note: "Took another job."));

        Assert.Equal(CandidateStatus.Closed, detail.Status);
        Assert.Equal(new CandidateClosing(ClosingOutcome.Withdrew, today, WithdrawalNotice.Phone, null), detail.Closing);
        Assert.Equal("Took another job.", detail.ReviewNote);
        Assert.Equal(ContractStatus.Signed, detail.Agreement!.Status);
        var written = today.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal($"The candidate withdrew. They told HR on {written} by phone. Note: Took another job.", await factory.ClosingReasonAsync(id));
        var signed = await admin.GetByteArrayAsync($"{DocumentsUrl}/{detail.Signature!.SignedDocumentId}/content");
        Assert.Equal(detail.Signature.SignedSha256, SigningKit.Sha256(signed));
    }

    [Theory]
    [InlineData("RightToWork", null, "A condition of the offer was not met: right to work.", "A condition of the offer was not met.")]
    [InlineData("HsInduction", null, "A condition of the offer was not met: H&S induction not completed.", "A condition of the offer was not met.")]
    [InlineData("Other", "A clean licence.", "A condition of the offer was not met: another condition written in the agreement. Note: A clean licence.",
        "A condition of the offer was not met. Note: A clean licence.")]
    [Trait("AC", "AC-46.9")]
    [Trait("AC", "AC-46.12")]
    public async Task An_unmet_condition_is_shown_in_words_and_stored_in_the_history_without_it(string condition, string? note, string shown, string stored)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);

        var detail = await CloseOkAsync(admin, id, new { outcome = "ConditionNotMet", condition, note });

        Assert.Equal(Enum.Parse<OfferCondition>(condition), detail.Closing!.Condition);
        Assert.Null(detail.Closing.WithdrewOn);
        Assert.Equal(shown, Assert.Single(detail.History, entry => entry.Action == CandidateAuditActions.Closed).Reason);
        Assert.Equal(stored, await factory.ClosingReasonAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-46.10")]
    [Trait("AC", "AC-49.2")]
    public async Task The_longest_note_fits_into_one_history_entry_and_a_longer_one_is_refused()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        using (var tooLong = await CloseWithAsync(admin, id, new { outcome = "EnteredInError", note = new string('n', 501) }))
        {
            await AssertInvalidAsync(tooLong, "note");
        }

        var note = new string('n', 500);
        await CloseOkAsync(admin, id, new { outcome = "EnteredInError", note });

        Assert.Equal($"Entered in error or duplicate. Note: {note}", await factory.ClosingReasonAsync(id));
    }

    [Theory]
    [InlineData("""{"reason":"Position filled."}""", "outcome")]
    [InlineData("""{"reason":"  "}""", "reason")]
    [InlineData("""{}""", "reason")]
    [InlineData("""{"outcome":"EnteredInError","note":"x","reason":"Also."}""", "reason")]
    [InlineData("""{"outcome":"EnteredInError","note":"x","toldBy":"Phone"}""", "toldBy")]
    [InlineData("""{"outcome":"Withdrew","toldBy":"Phone"}""", "toldOn")]
    [InlineData("""{"outcome":"Withdrew","toldOn":"2999-01-01","toldBy":"Phone"}""", "toldOn")]
    [InlineData("""{"outcome":"Withdrew","toldOn":"2020-01-01","toldBy":"Phone"}""", "toldOn")]
    [InlineData("""{"outcome":"ConditionNotMet"}""", "condition")]
    [InlineData("""{"outcome":"ConditionNotMet","condition":"Other"}""", "note")]
    [InlineData("""{"outcome":"EnteredInError"}""", "note")]
    [InlineData("""{"outcome":7,"note":"x"}""", "outcome")]
    [InlineData("""{"reason":"Position filled.","note":"x"}""", "note")]
    [Trait("AC", "AC-46.7")]
    [Trait("AC", "AC-49.2")]
    [Trait("AC", "AC-49.12")]
    public async Task A_refused_request_names_the_field_and_changes_nothing(string json, string field)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);
        var rows = (await factory.AuditLogsAsync(id)).Count;

        using var response = await admin.PostAsync(
            $"{CandidatesUrl}/{id}/close", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        await AssertInvalidAsync(response, field);
        var candidate = await factory.CandidateAsync(id);
        Assert.Equal((CandidateStatus.ContractSigned, null, null), (candidate.Status, candidate.ClosingOutcome, candidate.ReviewNote));
        Assert.Equal(rows, (await factory.AuditLogsAsync(id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-49.3")]
    public async Task The_refusals_after_signing_say_what_to_choose()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);

        using var reason = await CloseAsync(admin, id);
        using var induction = await CloseWithAsync(admin, id, new { outcome = "ConditionNotMet", condition = "HsInduction" });

        await AssertInvalidAsync(reason, "outcome", "The candidate has signed the agreement. Choose what happened.");
        await AssertInvalidAsync(induction, "condition", "The candidate has signed the H&S induction. Choose another condition.");
    }

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.ContractReady)]
    [Trait("AC", "AC-46.7")]
    [Trait("AC", "AC-49.7")]
    public async Task An_outcome_for_a_candidate_who_has_not_signed_is_refused_and_a_reason_still_closes(CandidateStatus status)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);

        using var outcome = await CloseWithAsync(admin, id, new { outcome = "EnteredInError", note = "Twice." });

        await AssertInvalidAsync(outcome, "outcome");
        var detail = await CloseOkAsync(admin, id, new { reason = new string('r', 1000) });
        Assert.Null(detail.Closing);
    }

    [Theory]
    [InlineData(CandidateStatus.Active)]
    [InlineData(CandidateStatus.Closed)]
    [Trait("AC", "AC-49.12")]
    public async Task An_active_or_closed_candidate_answers_conflict_to_an_outcome(CandidateStatus status)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);

        using var outcome = await CloseWithAsync(admin, id, Withdrawal(new DateOnly(2020, 1, 1)));
        using var reason = await CloseAsync(admin, id);

        var message = status == CandidateStatus.Active
            ? "This candidate was already activated and can no longer be closed."
            : "This candidate is already closed.";
        await AssertFieldErrorAsync(outcome, HttpStatusCode.Conflict, "status", message);
        await AssertFieldErrorAsync(reason, HttpStatusCode.Conflict, "status", message);
    }

    [Fact]
    [Trait("AC", "AC-49.10")]
    public async Task A_ready_candidate_without_a_signature_needs_an_outcome_with_no_earliest_day()
    {
        using var admin = await AdminAsync();
        // Moved by the entity: no signature row, as a candidate from before the agreement flow.
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        Assert.Empty(await factory.SignaturesOfAsync(id));
        using (var reason = await CloseAsync(admin, id))
        {
            await AssertInvalidAsync(reason, "outcome");
        }

        var detail = await CloseOkAsync(admin, id, Withdrawal(new DateOnly(2001, 2, 3), "Letter"));

        Assert.Equal(new DateOnly(2001, 2, 3), detail.Closing!.WithdrewOn);
    }

    [Fact]
    [Trait("AC", "AC-49.1")]
    public async Task Closing_after_signing_keeps_the_access_rules()
    {
        var tenants = await factory.TwoTenantsAsync();
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);
        using var anonymous = factory.CreateClient();

        using var unauthenticated = await CloseWithAsync(anonymous, id, Withdrawal());
        using var forbidden = await admin.SendWithoutAsync(
            HttpMethod.Post, $"{CandidatesUrl}/{id}/close", [PermissionKey.CandidatesManage], Withdrawal());
        using var otherTenant = await CloseWithAsync(tenants.B.Admin, id, Withdrawal());
        using var unknown = await CloseWithAsync(admin, Guid.NewGuid(), Withdrawal());

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
    }
}
