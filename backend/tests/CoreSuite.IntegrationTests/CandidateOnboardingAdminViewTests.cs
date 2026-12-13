using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What HR sees of the wizard on the candidate detail, and who may see it.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateOnboardingAdminViewTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-10.16")]
    public async Task The_detail_shows_every_submitted_field_in_full_with_the_follow_up_answers_flagged()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();
        await CompleteWizardAsync(client, TokenOf(created));
        using var submitted = await PostSubmitAsync(client, TokenOf(created));
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);

        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{created.Candidate.Id}"))!;

        Assert.Equal(25.5m, detail.PayRate);
        Assert.Equal("Jane", detail.Onboarding.LegalFirstName);
        Assert.Equal("Quinn", detail.Onboarding.LegalMiddleName);
        Assert.Equal("Doe", detail.Onboarding.LegalLastName);
        Assert.Equal(new DateOnly(1990, 5, 17), detail.DateOfBirth);
        Assert.Equal("1 Queen Street, Auckland", detail.Address);
        Assert.Equal("021 555 0100", detail.Phone);
        Assert.Equal("Alex Doe", detail.EmergencyContactName);
        Assert.Equal(WorkRightsStatus.NzCitizen, detail.Onboarding.WorkRightsStatus);
        Assert.Null(detail.Onboarding.VisaExpiryDate);
        Assert.False(detail.Onboarding.VisaExpired);
        // The IRD number and the bank account are shown in full: payroll needs them.
        Assert.Equal("049091850", detail.Onboarding.IrdNumber);
        Assert.Equal("M", detail.Onboarding.TaxCode);
        Assert.Equal(KiwiSaverStatus.Enrolled, detail.Onboarding.KiwiSaverStatus);
        Assert.Equal(3.5m, detail.Onboarding.KiwiSaverRate);
        Assert.Equal("12-3456-7890123-000", detail.Onboarding.BankAccount);
        var health = detail.Onboarding.Health!;
        Assert.True(health.Allergies.NeedsFollowUp);
        Assert.Equal("Peanuts", health.Allergies.Details);
        Assert.False(health.CommunicableIllness.NeedsFollowUp);
        Assert.False(health.SkinCondition.NeedsFollowUp);
        Assert.False(health.ChillerFitness.NeedsFollowUp);
        Assert.False(health.ManualLifting.NeedsFollowUp);
        Assert.Contains(detail.Documents, document => document.DocumentTypeCode == "RightToWork");
    }

    [Fact]
    [Trait("AC", "AC-10.16")]
    [Trait("AC", "AC-10.15")]
    public async Task A_no_to_chiller_fitness_and_a_yes_to_illness_are_flagged_for_follow_up()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();
        using var saved = await PutStepAsync(client, TokenOf(created), "health", new
        {
            communicableIllness = new { yes = true, details = "Cold" },
            skinCondition = new { yes = false },
            allergies = new { yes = false },
            chillerFitness = new { yes = false, details = "Asthma" },
            manualLifting = new { yes = false, details = "Back" },
        });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var health = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{created.Candidate.Id}"))!.Onboarding.Health!;

        Assert.True(health.CommunicableIllness.NeedsFollowUp);
        Assert.False(health.SkinCondition.NeedsFollowUp);
        Assert.False(health.Allergies.NeedsFollowUp);
        Assert.True(health.ChillerFitness.NeedsFollowUp);
        Assert.True(health.ManualLifting.NeedsFollowUp);
    }

    [Fact]
    [Trait("AC", "AC-10.16")]
    public async Task A_visa_that_has_since_lapsed_is_marked_expired_and_one_ending_today_is_not()
    {
        using var admin = await AdminAsync();
        var lapsed = await CreateAsync(admin);
        var endingToday = await CreateAsync(admin);
        // Saved a month ago, while the dates were still valid: the entity takes the moment of the save as a parameter.
        var then = DateTimeOffset.UtcNow.AddDays(-30);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland")).DateTime);
        await ChangeAsync(factory, lapsed.Candidate.Id, candidate => candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, today.AddDays(-10), then));
        await ChangeAsync(factory, endingToday.Candidate.Id, candidate => candidate.SaveRightToWork(WorkRightsStatus.StudentVisa, today, then));

        var lapsedDetail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{lapsed.Candidate.Id}"))!;
        var todayDetail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{endingToday.Candidate.Id}"))!;

        Assert.True(lapsedDetail.Onboarding.VisaExpired);
        Assert.Equal(today.AddDays(-10), lapsedDetail.Onboarding.VisaExpiryDate);
        Assert.False(todayDetail.Onboarding.VisaExpired);
    }

    [Fact]
    [Trait("AC", "AC-10.17")]
    public async Task The_detail_with_the_wizard_data_needs_an_admin()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();
        await CompleteWizardAsync(client, TokenOf(created));
        using var staff = await factory.CreateStaffClientAsync();

        using var anonymous = await client.GetAsync($"{CandidatesUrl}/{created.Candidate.Id}");
        using var withoutRole = await staff.GetAsync($"{CandidatesUrl}/{created.Candidate.Id}");
        using var list = await client.GetAsync(CandidatesUrl);
        using var create = await client.PostAsJsonAsync(CandidatesUrl, new { fullName = "X", email = UniqueEmail(), positionTitle = "Y", payRate = 20, startDate = CandidatesApiTests.FutureStartDate });

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, withoutRole.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        foreach (var response in new[] { anonymous, withoutRole })
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("049091850", body);
            Assert.DoesNotContain("12-3456", body);
        }
    }

    [Fact]
    [Trait("AC", "AC-10.17")]
    public async Task One_links_form_never_shows_another_candidates_wizard_answers()
    {
        using var admin = await AdminAsync();
        var alice = await CreateAsync(admin, fullName: "Alice Example");
        var bob = await CreateAsync(admin, fullName: "Bob Example");
        using var client = factory.CreateClient();
        await CompleteWizardAsync(client, TokenOf(alice));

        var bobForm = await client.GetStringAsync($"{PortalUrl}/{TokenOf(bob)}");
        using var bobSave = await PutStepAsync(
            client, TokenOf(bob), "health", Edit(ValidHealth, ("allergies", new { yes = true, details = "Shellfish" })));

        Assert.Equal(HttpStatusCode.OK, bobSave.StatusCode);
        Assert.DoesNotContain("049091850", bobForm);
        Assert.DoesNotContain("Jane", bobForm);
        Assert.Equal("Peanuts", (await factory.CandidateAsync(alice.Candidate.Id)).HealthDeclarations!.Allergies.Details);
        Assert.Equal("Shellfish", (await factory.CandidateAsync(bob.Candidate.Id)).HealthDeclarations!.Allergies.Details);
        Assert.Null((await factory.CandidateAsync(bob.Candidate.Id)).LegalFirstName);
    }
}
