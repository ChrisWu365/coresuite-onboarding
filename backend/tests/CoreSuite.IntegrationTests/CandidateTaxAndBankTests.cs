using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Wizard step 3: IRD number, IR330 tax code, KiwiSaver and the bank account.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateTaxAndBankTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Theory]
    [Trait("AC", "AC-10.11")]
    [InlineData("49091850", "049091850")]
    [InlineData("49-091-850", "049091850")]
    [InlineData("136 410 132", "136410132")]
    [InlineData(" 35901981 ", "035901981")]
    public async Task A_valid_ird_number_is_stored_as_nine_digits_encrypted(string typed, string stored)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("irdNumber", typed)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(stored, (await factory.CandidateAsync(id)).IrdNumber);
        var raw = await factory.RawColumnsAsync(id);
        Assert.NotNull(raw.IrdNumber);
        Assert.DoesNotContain(stored, raw.IrdNumber);
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        Assert.Equal(stored, form.Onboarding.IrdNumber);
    }

    [Theory]
    [Trait("AC", "AC-10.11")]
    [InlineData("136410133")]
    [InlineData("12345678")]
    [InlineData("9125568")]
    [InlineData("150000001")]
    [InlineData("09999999")]
    [InlineData("13641013A")]
    [InlineData("")]
    public async Task An_invalid_ird_number_returns_400_with_the_fixed_message_and_nothing_is_saved(string typed)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("irdNumber", typed)));

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "irdNumber", "This is not a valid IRD number.");
        Assert.Null((await factory.CandidateAsync(id)).IrdNumber);
        Assert.Null((await factory.CandidateAsync(id)).BankAccount);
    }

    [Theory]
    [Trait("AC", "AC-10.12")]
    [InlineData("M")]
    [InlineData("ME SL")]
    [InlineData("sb sl")]
    [InlineData("CAE")]
    [InlineData("EDW")]
    [InlineData("NSW")]
    [InlineData("STC")]
    [InlineData("WT")]
    public async Task A_listed_tax_code_is_stored_encrypted(string code)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("taxCode", code)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(code.ToUpperInvariant(), (await factory.CandidateAsync(id)).TaxCode);
        Assert.NotEqual(code.ToUpperInvariant(), (await factory.RawColumnsAsync(id)).TaxCode);
    }

    [Theory]
    [Trait("AC", "AC-10.12")]
    [InlineData("")]
    [InlineData("X")]
    [InlineData("MSL")]
    [InlineData("M XX")]
    public async Task Any_other_tax_code_returns_400(string code)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("taxCode", code)));

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "taxCode", "Choose a tax code from the list.");
        Assert.Null((await factory.CandidateAsync(id)).TaxCode);
    }

    [Theory]
    [Trait("AC", "AC-10.13")]
    [InlineData("Enrolled", 3.0)]
    [InlineData("Enrolled", 3.5)]
    [InlineData("Enrolled", 4.0)]
    [InlineData("Enrolled", 6.0)]
    [InlineData("Enrolled", 8.0)]
    [InlineData("Enrolled", 10.0)]
    [InlineData("OptOut", null)]
    [InlineData("SavingsSuspension", null)]
    [InlineData("NotEligible", null)]
    public async Task A_valid_kiwisaver_choice_is_stored_encrypted(string status, double? rate)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var kiwiSaverRate = rate is null ? (object?)Missing : (decimal)rate.Value;

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("kiwiSaverStatus", status), ("kiwiSaverRate", kiwiSaverRate)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(Enum.Parse<KiwiSaverStatus>(status), row.KiwiSaverStatus);
        Assert.Equal(rate is null ? null : (decimal)rate.Value, row.KiwiSaverRate);
        var raw = await factory.RawColumnsAsync(id);
        Assert.NotEqual(status, raw.KiwiSaverStatus);
        Assert.Equal(rate is null, raw.KiwiSaverRate is null);
    }

    [Theory]
    [Trait("AC", "AC-10.13")]
    [InlineData("Enrolled", null)]
    [InlineData("Enrolled", 5.0)]
    [InlineData("Enrolled", 0.0)]
    [InlineData("Enrolled", 3.25)]
    [InlineData("OptOut", 3.0)]
    [InlineData("SavingsSuspension", 4.0)]
    [InlineData("NotEligible", 10.0)]
    public async Task A_missing_unlisted_or_unexpected_rate_returns_400(string status, double? rate)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var kiwiSaverRate = rate is null ? (object?)Missing : (decimal)rate.Value;

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("kiwiSaverStatus", status), ("kiwiSaverRate", kiwiSaverRate)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"kiwiSaverRate\"", await response.Content.ReadAsStringAsync());
        Assert.Null((await factory.CandidateAsync(id)).KiwiSaverStatus);
    }

    [Theory]
    [Trait("AC", "AC-10.14")]
    [InlineData("12-3456-7890123-00", "12-3456-7890123-000")]
    [InlineData("12-3456-7890123-000", "12-3456-7890123-000")]
    [InlineData("12 3456 7890123 07", "12-3456-7890123-007")]
    [InlineData("123456789012300", "12-3456-7890123-000")]
    public async Task A_bank_account_is_stored_normalised_and_encrypted(string typed, string stored)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("bankAccount", typed)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(stored, (await factory.CandidateAsync(id)).BankAccount);
        Assert.DoesNotContain("3456", (await factory.RawColumnsAsync(id)).BankAccount!);
    }

    [Theory]
    [Trait("AC", "AC-10.14")]
    [InlineData("")]
    [InlineData("12-3456-7890123")]
    [InlineData("12-3456-7890123-0")]
    [InlineData("12-3456-7890123-0000")]
    [InlineData("12-345-7890123-00")]
    [InlineData("ab-3456-7890123-00")]
    [InlineData("1234567890123 01")]
    public async Task Any_other_bank_account_shape_returns_400_with_the_fixed_message(string typed)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("bankAccount", typed)));

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "bankAccount", "Enter the account as 12-3456-7890123-00.");
        Assert.Null((await factory.CandidateAsync(id)).BankAccount);
    }

    [Fact]
    [Trait("AC", "AC-10.5")]
    public async Task The_completed_steps_follow_the_saved_steps_and_a_missing_status_is_refused()
    {
        var (_, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var tax = await PutStepAsync(client, token, "tax-and-bank", ValidTaxAndBank);
        using var noStatus = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("kiwiSaverStatus", Missing)));

        Assert.Equal([OnboardingStep.TaxAndBank], (await tax.Content.ReadFromJsonAsync<StepSavedResponse>())!.CompletedSteps);
        Assert.Equal(HttpStatusCode.BadRequest, noStatus.StatusCode);
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        Assert.Equal([OnboardingStep.TaxAndBank], form.CompletedSteps);
        Assert.Equal(KiwiSaverStatus.Enrolled, form.Onboarding.KiwiSaverStatus);
        Assert.Equal(3.5m, form.Onboarding.KiwiSaverRate);
    }
}
