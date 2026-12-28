using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SignedCloseKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The rules of closing after signing that depend on what is stored about the candidate (slice 49).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateSignedCloseRecordTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-46.8")]
    public async Task The_earliest_day_is_the_new_zealand_day_of_the_signing()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);
        // 10 January in UTC, already 11 January in New Zealand.
        var signedAt = new DateTimeOffset(2020, 1, 10, 23, 30, 0, TimeSpan.Zero);
        var rows = await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.contract_signatures SET signed_at = {signedAt} WHERE candidate_id = {id}"));
        Assert.Equal(1, rows);

        using var dayBefore = await CloseWithAsync(admin, id, Withdrawal(new DateOnly(2020, 1, 10)));

        await AssertFieldErrorAsync(
            dayBefore, HttpStatusCode.BadRequest, "toldOn", "The date they told HR cannot be before the day they signed the agreement.");
        var detail = await CloseOkAsync(admin, id, Withdrawal(new DateOnly(2020, 1, 11)));
        Assert.Equal(new DateOnly(2020, 1, 11), detail.Closing!.WithdrewOn);
    }

    // A data migration moved some candidates to ReadyForActivation without an induction (see ReadyForActivationQueue).
    [Fact]
    [Trait("AC", "AC-46.9")]
    [Trait("AC", "AC-49.10")]
    public async Task A_ready_candidate_without_an_induction_may_be_closed_for_the_induction()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);

        var detail = await CloseOkAsync(admin, id, new { outcome = "ConditionNotMet", condition = "HsInduction" });

        Assert.Equal(OfferCondition.HsInduction, detail.Closing!.Condition);
    }

    // The condition is personal information of the same kind as the work rights status (AC-10.9): no column holds it in plain text.
    [Fact]
    [Trait("AC", "AC-46.12")]
    public async Task The_unmet_condition_is_stored_as_ciphertext_only_and_still_shown_on_the_detail()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.ContractSignedAsync(admin);

        await CloseOkAsync(admin, id, new { outcome = "ConditionNotMet", condition = "RightToWork" });

        var raw = await factory.QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT unmet_condition AS "Value" FROM hr.candidates WHERE id = {id}""").SingleAsync());
        Assert.DoesNotContain("RightToWork", raw, StringComparison.Ordinal);
        var stored = await factory.ClosingReasonAsync(id);
        Assert.DoesNotContain("right to work", stored, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RightToWork", stored, StringComparison.OrdinalIgnoreCase);
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        Assert.Equal(OfferCondition.RightToWork, detail.Closing!.Condition);
        Assert.Equal(
            "A condition of the offer was not met: right to work.",
            Assert.Single(detail.History, entry => entry.Action == CandidateAuditActions.Closed).Reason);
    }
}
