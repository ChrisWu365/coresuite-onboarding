using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Wizard step 1: legal names, date of birth, address, mobile phone and emergency contact.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateIdentityStepTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Fact]
    [Trait("AC", "AC-10.5")]
    [Trait("AC", "AC-10.8")]
    public async Task Saving_the_identity_returns_200_stores_it_encrypted_and_a_reload_shows_it()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("legalFirstName", "  Jane  "), ("legalMiddleName", "")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([OnboardingStep.Identity], (await response.Content.ReadFromJsonAsync<StepSavedResponse>())!.CompletedSteps);
        var row = await factory.CandidateAsync(id);
        Assert.Equal("Jane", row.LegalFirstName);
        Assert.Null(row.LegalMiddleName);
        Assert.Equal("Doe", row.LegalLastName);
        Assert.Equal(new DateOnly(1990, 5, 17), row.DateOfBirth);
        Assert.Equal(CandidateStatus.Invited, row.Status);
        var raw = await factory.RawColumnsAsync(id);
        Assert.NotNull(raw.LegalFirstName);
        Assert.DoesNotContain("Jane", raw.LegalFirstName);
        Assert.DoesNotContain("Queen", raw.Address!);
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.StepSaved], await factory.AuditActionsAsync(id));
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        Assert.Equal("Jane", form.Onboarding.LegalFirstName);
        Assert.Equal("1 Queen Street, Auckland", form.Address);
        Assert.Equal("Alex Doe", form.EmergencyContactName);
        Assert.Equal([OnboardingStep.Identity], form.CompletedSteps);
    }

    [Fact]
    [Trait("AC", "AC-10.5")]
    public async Task Saving_again_replaces_the_answers()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        using var first = await PutStepAsync(client, token, "identity", ValidIdentity);

        using var second = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("legalLastName", "Smith"), ("legalMiddleName", Missing)));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.Equal("Smith", row.LegalLastName);
        Assert.Null(row.LegalMiddleName);
    }

    [Theory]
    [Trait("AC", "AC-10.5")]
    [Trait("AC", "AC-10.8")]
    [InlineData("legalFirstName", "", "Legal first name is required.")]
    [InlineData("legalLastName", "   ", "Legal last name is required.")]
    [InlineData("dateOfBirth", null, "Date of birth is required.")]
    [InlineData("dateOfBirth", "2999-01-01", "Date of birth must be in the past.")]
    [InlineData("dateOfBirth", "1850-01-01", "Date of birth must be within the last 120 years.")]
    [InlineData("address", "", "Address is required.")]
    [InlineData("phone", "  ", "Mobile phone is required.")]
    [InlineData("emergencyContactName", "", "Emergency contact name is required.")]
    [InlineData("emergencyContactRelationship", "", "Emergency contact relationship is required.")]
    [InlineData("emergencyContactPhone", "", "Emergency contact phone is required.")]
    public async Task A_blank_or_invalid_field_returns_400_naming_it_and_nothing_is_saved(string field, string? value, string message)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, (field, value)));

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, field, message);
        var row = await factory.CandidateAsync(id);
        Assert.Null(row.LegalFirstName);
        Assert.Null(row.DateOfBirth);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-10.8")]
    public async Task A_missing_field_and_a_malformed_date_return_400()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var missing = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("legalFirstName", Missing)));
        using var malformed = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("dateOfBirth", "17/05/1990")));

        await AssertFieldErrorAsync(missing, HttpStatusCode.BadRequest, "legalFirstName", "Legal first name is required.");
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Null((await factory.CandidateAsync(id)).LegalFirstName);
    }

    [Fact]
    [Trait("AC", "AC-10.8")]
    public async Task Values_at_their_maximum_length_are_saved_and_one_more_character_returns_400()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        (string Field, int Max, string Label)[] limits =
        [
            ("legalFirstName", 100, "Legal first name"), ("legalMiddleName", 100, "Legal middle name"), ("legalLastName", 100, "Legal last name"),
            ("address", 500, "Address"), ("phone", 50, "Mobile phone"), ("emergencyContactName", 200, "Emergency contact name"),
            ("emergencyContactRelationship", 100, "Emergency contact relationship"), ("emergencyContactPhone", 50, "Emergency contact phone"),
        ];

        using var atLimit = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, [.. limits.Select(limit => (limit.Field, (object?)new string('x', limit.Max)))]));
        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);

        foreach (var (field, max, label) in limits)
        {
            using var over = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, (field, new string('x', max + 1))));
            await AssertFieldErrorAsync(over, HttpStatusCode.BadRequest, field, $"{label} must be at most {max} characters.");
        }

        Assert.Equal(new string('x', 100), (await factory.CandidateAsync(id)).LegalFirstName);
    }
}
