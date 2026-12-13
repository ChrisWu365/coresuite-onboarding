using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Wizard step 4: the five health declarations.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateHealthStepTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Fact]
    [Trait("AC", "AC-10.15")]
    public async Task The_answers_are_stored_encrypted_and_the_form_returns_them_with_the_follow_up_verdict()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "health", ValidHealth);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([OnboardingStep.Health], (await response.Content.ReadFromJsonAsync<StepSavedResponse>())!.CompletedSteps);
        var raw = await factory.RawColumnsAsync(id);
        Assert.NotNull(raw.HealthDeclarations);
        Assert.DoesNotContain("Peanuts", raw.HealthDeclarations);
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        var health = form.Onboarding.Health!;
        Assert.True(health.Allergies.Yes);
        Assert.Equal("Peanuts", health.Allergies.Details);
        Assert.True(health.Allergies.NeedsFollowUp);
        Assert.False(health.CommunicableIllness.NeedsFollowUp);
        Assert.False(health.ChillerFitness.NeedsFollowUp);
    }

    [Theory]
    [Trait("AC", "AC-10.15")]
    [InlineData("communicableIllness", true)]
    [InlineData("skinCondition", true)]
    [InlineData("allergies", true)]
    [InlineData("chillerFitness", false)]
    [InlineData("manualLifting", false)]
    public async Task Details_are_required_for_the_answer_that_needs_follow_up(string question, bool answerNeedingFollowUp)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var without = await PutStepAsync(client, token, "health", Edit(ValidHealth, (question, new { yes = answerNeedingFollowUp })));
        using var blank = await PutStepAsync(client, token, "health", Edit(ValidHealth, (question, new { yes = answerNeedingFollowUp, details = "   " })));
        using var given = await PutStepAsync(client, token, "health", Edit(ValidHealth, (question, new { yes = answerNeedingFollowUp, details = "See my doctor's note" })));

        await AssertFieldErrorAsync(without, HttpStatusCode.BadRequest, $"{question}.details", "Give details for this answer.");
        await AssertFieldErrorAsync(blank, HttpStatusCode.BadRequest, $"{question}.details", "Give details for this answer.");
        Assert.Equal(HttpStatusCode.OK, given.StatusCode);
        Assert.NotNull((await factory.RawColumnsAsync(id)).HealthDeclarations);
    }

    [Theory]
    [Trait("AC", "AC-10.15")]
    [InlineData("communicableIllness", false)]
    [InlineData("skinCondition", false)]
    [InlineData("allergies", false)]
    [InlineData("chillerFitness", true)]
    [InlineData("manualLifting", true)]
    public async Task An_answer_that_needs_no_follow_up_saves_without_details(string question, bool answerNeedingNoFollowUp)
    {
        var (_, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "health", Edit(ValidHealth, (question, new { yes = answerNeedingNoFollowUp })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-10.15")]
    public async Task Details_are_capped_at_500_characters_and_a_missing_answer_is_refused()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var atLimit = await PutStepAsync(client, token, "health", Edit(ValidHealth, ("allergies", new { yes = true, details = new string('x', 500) })));
        using var over = await PutStepAsync(client, token, "health", Edit(ValidHealth, ("allergies", new { yes = true, details = new string('x', 501) })));
        using var missingAnswer = await PutStepAsync(client, token, "health", Edit(ValidHealth, ("skinCondition", Missing)));
        using var noYes = await PutStepAsync(client, token, "health", Edit(ValidHealth, ("skinCondition", new { details = "x" })));

        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);
        await AssertFieldErrorAsync(over, HttpStatusCode.BadRequest, "allergies.details", "Details must be at most 500 characters.");
        Assert.Equal(HttpStatusCode.BadRequest, missingAnswer.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noYes.StatusCode);
        // The refused saves left the last good answers in place.
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        Assert.Equal(new string('x', 500), form.Onboarding.Health!.Allergies.Details);
        Assert.NotNull((await factory.RawColumnsAsync(id)).HealthDeclarations);
    }
}
